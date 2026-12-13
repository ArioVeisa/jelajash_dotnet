using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using Jelajah.Domain;
using Jelajah.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Jelajah.Api;

public record GatewayPayload([Required, StringLength(96)] string EventId, Guid PaymentId, [Required, StringLength(32)] string BookingCode, long Amount, [Required, StringLength(3)] string Currency, [Required, RegularExpression("^(SUCCEEDED|FAILED)$")] string Status);
public sealed class Payments(JelajahDb db, BookingService orders, TimeProvider clock, IConfiguration config, Notifications notifications)
{
    DateTimeOffset Now => clock.GetUtcNow();
    public bool Demo => config.GetValue<bool>("Demo:Seed");
    public static object View(Payment p, Booking b) => new { p.Id, b.Code, p.Status, p.Amount, p.Currency, p.Provider, p.GatewayReference, p.CreatedAt, b.ExpiresAt, bookingStatus=b.Status, accountNumber = p.Status is PaymentStatus.Pending or PaymentStatus.Failed ? "9900" + p.Id.ToString("N")[..10].Select(c => (Convert.ToInt32(c.ToString(), 16) % 10).ToString()).Aggregate("", (a,c) => a+c) : null };
    public async Task<Payment> Create(Booking b, string rawKey, CancellationToken ct)
    {
        if (!Demo) throw new Rule("Payment gateway belum dikonfigurasi.", 503);
        var key = BookingService.Idempotency(rawKey);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await orders.Lock($"order:{b.Id}", ct); await db.Entry(b).ReloadAsync(ct);
        var p = await db.Payments.SingleOrDefaultAsync(x => x.BookingId == b.Id, ct);
        if (p is not null) return p;
        if (b.Status != BookingStatus.PendingPayment || b.ExpiresAt <= Now) throw new Rule("Pesanan tidak dapat dibayar.", 409);
        p = new Payment { BookingId = b.Id, Amount=b.Total, IdempotencyKey=key, CreatedAt=Now };
        db.Payments.Add(p); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return p;
    }
    public void Verify(byte[] raw, string? timestamp, string? signature)
    {
        var secret = config["Demo:WebhookSecret"];
        if (string.IsNullOrWhiteSpace(secret)) throw new Rule("Webhook sandbox belum dikonfigurasi.", 503);
        if (!long.TryParse(timestamp, out var unix) || unix < Now.ToUnixTimeSeconds()-300 || unix > Now.ToUnixTimeSeconds()+300 || signature is not { Length:64 }) throw new Rule("Signature webhook tidak valid.", 401);
        byte[] observed;
        try { observed=Convert.FromHexString(signature); } catch (FormatException) { throw new Rule("Signature webhook tidak valid.",401); }
        var input=Encoding.ASCII.GetBytes(timestamp+".").Concat(raw).ToArray();
        var expected=HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), input);
        if (!CryptographicOperations.FixedTimeEquals(expected, observed)) throw new Rule("Signature webhook tidak valid.",401);
    }
    public async Task Apply(GatewayPayload e, CancellationToken ct)
    {
        var found=await db.Payments.AsNoTracking().SingleOrDefaultAsync(x => x.Id==e.PaymentId,ct) ?? throw new Rule("Pembayaran tidak ditemukan.",404);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await orders.Lock("webhook:"+e.EventId,ct); await orders.Lock($"order:{found.BookingId}",ct);
        var hash=BookingService.Hash(e); var logged=await db.Events.FindAsync([e.EventId],ct);
        if (logged is not null)
        {
            if (logged.Hash != hash) throw new Rule("Event telah dipakai dengan isi berbeda.",409);
            return;
        }
        var p=await db.Payments.SingleAsync(x=>x.Id==e.PaymentId,ct);
        var b=await db.Bookings.SingleAsync(x=>x.Id==p.BookingId,ct);
        await db.Entry(p).ReloadAsync(ct); await db.Entry(b).ReloadAsync(ct);
        if (e.Amount!=p.Amount || e.Currency!=p.Currency || e.BookingCode!=b.Code || e.Status is not ("SUCCEEDED" or "FAILED")) throw new Rule("Referensi, mata uang, jumlah, atau status tidak cocok.",400);
        if (p.Status is PaymentStatus.Pending or PaymentStatus.Failed)
        {
            if (b.Status!=BookingStatus.PendingPayment || b.ExpiresAt<=Now) throw new Rule("Pembayaran sudah tidak dapat diterima.",409);
            if (e.Status=="SUCCEEDED")
            {
                if (!b.MarkPaid(Now,e.Amount,e.Currency)) throw new Rule("Pembayaran sudah tidak dapat diterima.",409);
                p.Status=PaymentStatus.Succeeded;
            }
            else p.Status=PaymentStatus.Failed;
            p.UpdatedAt=Now; p.GatewayReference=e.EventId;
            orders.Audit("sandbox", "PAYMENT_"+e.Status, b.Code);
        }
        db.Events.Add(new GatewayEvent { Id=e.EventId, Hash=hash, ReceivedAt=Now });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public async Task<bool> Confirm(Guid id, string actor, CancellationToken ct)
    {
        if (!Demo) throw new Rule("Provider belum dikonfigurasi.",503);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await orders.Lock($"order:{id}",ct);
        var b=await db.Bookings.SingleOrDefaultAsync(x=>x.Id==id,ct);
        if (b is null) return false;
        await db.Entry(b).ReloadAsync(ct);
        if (!b.ConfirmProvider("DEMO-"+b.Code,Now)) return false;
        orders.Audit(actor,"DOCUMENT_ISSUED",b.Code);
        notifications.Issued(b);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return true;
    }
    public async Task ReviewRefund(Refund refund, bool approved, string reason, string actor, CancellationToken ct)
    {
        if (!Demo) throw new Rule("Payment gateway belum dikonfigurasi.",503);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await orders.Lock($"order:{refund.BookingId}",ct); await db.Entry(refund).ReloadAsync(ct);
        var b=await db.Bookings.SingleAsync(x=>x.Id==refund.BookingId,ct);
        var p=await db.Payments.SingleAsync(x=>x.Id==refund.PaymentId,ct);
        if (refund.Status!=RefundStatus.Requested || b.Status!=BookingStatus.CancelRequested || p.Status!=PaymentStatus.Succeeded) throw new Rule("Refund tidak dapat ditinjau ulang.",409);
        if (approved)
        {
            await orders.Release(b,ct);
            p.Status=refund.Amount < p.Amount ? PaymentStatus.PartiallyRefunded : PaymentStatus.Refunded; p.UpdatedAt=Now;
            notifications.Refund(b);
        }
        b.ReviewCancellation(approved); refund.Status=approved?RefundStatus.Completed:RefundStatus.Rejected; refund.ReviewReason=reason;
        orders.Audit(actor,approved?"REFUND_COMPLETED":"REFUND_REJECTED",b.Code);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
}
