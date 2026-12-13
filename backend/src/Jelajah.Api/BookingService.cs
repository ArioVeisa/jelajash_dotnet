using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text.Json;
using Jelajah.Domain;
using Jelajah.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Jelajah.Api;

public sealed record Traveler([Required, StringLength(100, MinimumLength = 2)] string Name, [StringLength(15)] string? IdentityType, [StringLength(25)] string? IdentityNumber);
public sealed record BookingInput([Required] Selection Selection, [Required, EmailAddress, StringLength(254)] string Email, [Required, StringLength(32, MinimumLength = 8), RegularExpression(@"^[0-9+ ()-]+$")] string Phone, [Required, MinLength(1), MaxLength(12)] Traveler[] Travelers, bool Accepted, long ExpectedTotal, [MaxLength(6)] string[]? Seats = null);

public sealed class BookingService(JelajahDb db, Catalog catalog, TimeProvider clock, IDataProtectionProvider protection,RailSeats seats,IConfiguration config)
{
    public static string Idempotency(string? key) => key is { Length: >= 8 and <= 100 } && key.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.') ? key : throw new Rule("Idempotency-Key wajib, 8 sampai 100 karakter.");
    public static string Hash(object value) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));
    public static object View(Booking b, Payment? p = null, Refund? refund = null, string[]? seats = null) => new { b.Code, b.Product, b.Title, b.Option, b.Description, b.Policy, b.Units, b.Subtotal, b.Tax, b.Fee, b.Discount, b.Total, b.Status, b.CreatedAt, b.ExpiresAt, b.PaidAt, b.IssuedAt, b.CancelUntil, b.CancelReason, b.DocumentReady, b.TravelDate,b.TravelEnd,b.HotelId,seats, paymentId = p?.Id, paymentStatus = p?.Status, refund = refund is null ? null : new { refund.Status, refund.Amount, refund.ReviewReason } };
    public void Audit(string actor, string action, string entity) => db.Audits.Add(new Audit { Actor = actor, Action = action, Entity = entity, CreatedAt = clock.GetUtcNow() });

    public async Task Lock(string key, CancellationToken ct)
        => await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);

    public async Task<Booking> Create(string user, string product, string rawKey, BookingInput input, CancellationToken ct)
    {
        var key = Idempotency(rawKey); var s = input.Selection;
        // Keep existing idempotency fingerprints valid when the optional seat picker is unused.
        var hash = input.Seats is {Length:>0} ? Hash(input) : Hash(new {input.Selection,input.Email,input.Phone,input.Travelers,input.Accepted,input.ExpectedTotal});
        if (product is not ("train" or "hotel")) throw new Rule("Produk tidak ditemukan.", 404);
        if(input.Seats is {Length:>0} && (product!="train"||!config.GetValue<bool>("Demo:Seed")))throw new Rule("Pemilihan kursi belum tersedia untuk pesanan ini.");
        if (!input.Accepted) throw new Rule("Setujui syarat pemesanan terlebih dahulu.");
        if (input.Phone.Count(char.IsAsciiDigit) is < 8 or > 16) throw new Rule("Nomor ponsel harus memuat 8–16 angka.");
        var travelers = input.Travelers;
        if (travelers.Length != (product == "train" ? s.Passengers : 1) || travelers.Any(t => t is null || t.Name.Trim().Length < 2)) throw new Rule("Lengkapi nama setiap penumpang atau tamu utama.");
        if (product == "train" && travelers.Any(t => t.IdentityType switch { "KTP" => t.IdentityNumber is not { Length: 16 } || !t.IdentityNumber.All(char.IsAsciiDigit), "PASSPORT" => t.IdentityNumber is not { Length: >= 6 and <= 16 } || !t.IdentityNumber.All(char.IsAsciiLetterOrDigit), _ => true })) throw new Rule("Isi identitas kereta yang valid untuk tiap penumpang.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await Lock($"booking:{user}:{key}", ct);
        var existing = await db.Bookings.FirstOrDefaultAsync(x => x.UserId == user && x.IdempotencyKey == key, ct);
        if (existing is not null)
        {
            if (existing.RequestHash != hash || existing.Product != product) throw new Rule("Kunci ini sudah dipakai untuk permintaan berbeda.", 409);
            return existing;
        }
        var keys = product == "train" ? new[] { Catalog.Key(product, Catalog.TrainKey(s.ScheduleId ?? "", s.Class ?? ""), catalog.Date(s.DepartureDate)) } : HotelKeys(s);
        foreach (var k in keys.Order(StringComparer.Ordinal)) await Lock(k, ct);
        var offer = await catalog.Quote(product, s, ct);
        if (offer.Available < offer.Units) throw new Rule("Stok sudah tidak tersedia. Pilih jadwal atau kamar lain.", 409);
        if (offer.Total != input.ExpectedTotal) throw new Rule("Harga berubah. Periksa total terbaru terlebih dahulu.", 409);
        Inventory? railStock=null;
        foreach (var k in offer.InventoryKeys)
        {
            var inventory = await db.Inventory.FindAsync([k], ct);
            if (inventory is null)
            {
                var day = DateOnly.ParseExact(k[^10..], "yyyy-MM-dd");
                var price = product == "train" ? offer.Subtotal / offer.Units : (await db.Rooms.SingleAsync(x => x.Id == offer.OfferId, ct)).NightlyRate;
                inventory = new Inventory { Id = k, Product = product, OfferId = offer.OfferId, Date = day, Capacity = Catalog.Capacity(product), UnitPrice = price };
                db.Inventory.Add(inventory);
            }
            inventory.Used += offer.Units;
            if(product=="train")railStock=inventory;
        }
        var now = clock.GetUtcNow();
        var b = new Booking
        {
            Code = "JLJ-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8)), UserId = user, IdempotencyKey = key, RequestHash = hash,
            Product = product, OfferId = offer.OfferId, InventoryKeys = string.Join(',', offer.InventoryKeys), Title = offer.Title,
            TravelDate=product=="train"?s.DepartureDate:s.CheckIn,TravelEnd=product=="hotel"?s.CheckOut:null,HotelId=product=="hotel"?s.HotelId:null,
            Option = offer.Option, Description = offer.Description, Policy = offer.Policy, Units = offer.Units, CancelUntil = offer.CancelUntil,
            Subtotal = offer.Subtotal, Tax = offer.Tax, Fee = offer.Fee, Discount = offer.Discount, Total = offer.Total,
            CreatedAt = now, ExpiresAt = now.AddMinutes(15), ContactEmail = input.Email, ContactPhone = input.Phone.Trim(), TravelerName = travelers[0].Name.Trim(),
            ProtectedTravelers = protection.CreateProtector("Jelajah.Booking.Travelers.v1").Protect(JsonSerializer.Serialize(travelers))
        };
        db.Bookings.Add(b);
        if(railStock is not null&&config.GetValue<bool>("Demo:Seed"))await seats.Allocate(b,railStock,input.Seats,ct);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return b;
    }
    string[] HotelKeys(Selection s)
    {
        var (a,b) = catalog.Stay(s.CheckIn,s.CheckOut);
        return Enumerable.Range(0,b.DayNumber-a.DayNumber).Select(i => Catalog.Key("hotel",s.RoomId ?? "",a.AddDays(i))).ToArray();
    }
    public async Task Release(Booking b, CancellationToken ct)
    {
        var keys = b.InventoryKeys.Split(',', StringSplitOptions.RemoveEmptyEntries);
        foreach (var k in keys.Order(StringComparer.Ordinal)) await Lock(k, ct);
        var rows = await db.Inventory.Where(x => keys.Contains(x.Id)).ToListAsync(ct);
        foreach (var row in rows) row.Used -= b.Units;
        if(b.Product=="train")await seats.Release(b.Id,ct);
    }
    public async Task<string[]> Reschedule(Booking b,DateOnly day,CancellationToken ct)
    {
        if(!config.GetValue<bool>("Demo:Seed"))throw new Rule("Reschedule belum tersedia untuk provider ini.",503);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await Lock($"order:{b.Id}",ct);await db.Entry(b).ReloadAsync(ct);
        if(b.Product!="train"||b.Status!=BookingStatus.Issued||b.CancelUntil is not {} cutoff||cutoff<=clock.GetUtcNow())throw new Rule("Pesanan tidak memenuhi syarat reschedule.",409);
        var oldKey=b.InventoryKeys;var offerParts=b.OfferId.Split(':');
        if(offerParts.Length!=2||string.IsNullOrEmpty(oldKey))throw new Rule("Data perjalanan belum mendukung perubahan jadwal.",409);
        var nextKey=Catalog.Key("train",b.OfferId,catalog.Date(day));
        if(oldKey==nextKey)return await seats.ForBooking(b.Id,ct);
        foreach(var k in new[]{oldKey,nextKey}.Order(StringComparer.Ordinal))await Lock(k,ct);
        var quote=await catalog.Quote("train",new Selection(offerParts[0],offerParts[1],day,b.Units,null,null,null,null,0,0,null),ct);
        if(quote.Subtotal!=b.Subtotal||quote.Fee!=b.Fee||quote.Tax!=b.Tax)throw new Rule("Tanggal itu memiliki tarif berbeda. Pesanan tidak diubah.",409);
        if(quote.Available<b.Units||quote.CancelUntil<=clock.GetUtcNow())throw new Rule("Jadwal baru tidak tersedia atau terlalu dekat dengan keberangkatan.",409);
        var oldRow=await db.Inventory.FindAsync([oldKey],ct)??throw new Rule("Inventori lama tidak ditemukan.",409);
        var nextRow=await db.Inventory.FindAsync([nextKey],ct);
        if(nextRow is null){nextRow=new Inventory{Id=nextKey,Product="train",OfferId=b.OfferId,Date=day,Capacity=Catalog.Capacity("train"),UnitPrice=quote.Subtotal/b.Units};db.Inventory.Add(nextRow);}
        oldRow.Used-=b.Units;nextRow.Used+=b.Units;
        await seats.Release(b.Id,ct);await seats.Allocate(b,nextRow,null,ct);
        b.InventoryKeys=nextKey;b.TravelDate=day;b.Description=quote.Description;b.CancelUntil=quote.CancelUntil;
        Audit(b.UserId,"TRAIN_RESCHEDULED",b.Code);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return await seats.ForBooking(b.Id,ct);
    }
    public async Task Expire(Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await Lock($"order:{id}", ct);
        var b = await db.Bookings.SingleOrDefaultAsync(x => x.Id == id, ct);
        var now = clock.GetUtcNow();
        if (b is null || !b.Expire(now)) return;
        await Release(b,ct);
        var p = await db.Payments.SingleOrDefaultAsync(x => x.BookingId == id, ct);
        if (p is { Status: PaymentStatus.Pending or PaymentStatus.Failed }) { p.Status = PaymentStatus.Expired; p.UpdatedAt = now; }
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public async Task Cancel(Booking b, string reason, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await Lock($"order:{b.Id}", ct); await db.Entry(b).ReloadAsync(ct);
        if (!b.RequestCancellation(clock.GetUtcNow(), reason)) throw new Rule("Pesanan tidak memenuhi syarat pembatalan.", 409);
        var p = await db.Payments.SingleAsync(x => x.BookingId == b.Id && x.Status == PaymentStatus.Succeeded, ct);
        var r = await db.Refunds.SingleOrDefaultAsync(x => x.BookingId == b.Id, ct);
        if (r is null) db.Refunds.Add(new Refund { BookingId=b.Id, PaymentId=p.Id, Amount=b.Total-b.Fee, Reason=reason, CreatedAt=clock.GetUtcNow() });
        else { r.Status=RefundStatus.Requested; r.Reason=reason; r.ReviewReason=null; }
        Audit(b.UserId, "CANCEL_REQUESTED", b.Code);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
}

public sealed class ReservationsWorker(IServiceScopeFactory scopes, TimeProvider clock, IConfiguration config, ILogger<ReservationsWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<JelajahDb>();
                var svc = scope.ServiceProvider.GetRequiredService<BookingService>();
                var now = clock.GetUtcNow();
                var ids = await db.Bookings.Where(x => x.Status == BookingStatus.PendingPayment && x.ExpiresAt <= now).OrderBy(x => x.ExpiresAt).Select(x => x.Id).Take(64).ToListAsync(stoppingToken);
                foreach (var id in ids) await svc.Expire(id, stoppingToken);
                if (config.GetValue<bool>("Demo:Seed") && config.GetValue("Demo:AutoConfirm", true))
                {
                    var cutoff = now.AddSeconds(-15);
                    var pending = await db.Bookings.Where(x => x.Status == BookingStatus.ConfirmationPending && x.PaidAt <= cutoff).Select(x => x.Id).Take(64).ToListAsync(stoppingToken);
                    var payments = scope.ServiceProvider.GetRequiredService<Payments>();
                    foreach (var id in pending) await payments.Confirm(id, "worker", stoppingToken);
                }
                await db.Sessions.Where(x => x.ExpiresAt <= now).ExecuteDeleteAsync(stoppingToken);
                await scope.ServiceProvider.GetRequiredService<Notifications>().Drain(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception e) { logger.LogError(e, "Jelajah reservation sweep failed"); }
        }
    }
}
