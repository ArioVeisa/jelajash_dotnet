using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using Jelajah.Domain;
using Jelajah.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Jelajah.Api;

[ApiController, Authorize, Route("api/v1")]
public sealed class BookingsController(JelajahDb db, BookingService service, Payments payments, IWebHostEnvironment environment,RailSeats seats,TimeProvider clock) : ControllerBase
{
    string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    Task<Booking?> Owned(string code, CancellationToken ct) => db.Bookings.SingleOrDefaultAsync(b => b.Code == code && b.UserId == Actor, ct);
    public record CancelInput([Required, StringLength(240, MinimumLength = 4)] string Reason);

    [HttpPost("bookings/{product:regex(^(train|hotel)$)}")]
    public async Task<IActionResult> Create(string product, BookingInput input, [FromHeader(Name="Idempotency-Key")] string? key, CancellationToken ct)
    {
        try { var b = await service.Create(Actor,product,BookingService.Idempotency(key),input,ct); return Created($"/api/v1/bookings/{b.Code}",BookingService.View(b,seats:b.Product=="train"?await seats.ForBooking(b.Id,ct):null)); }
        catch (Rule e) { return Problem(e.Message,statusCode:e.Status); }
    }
    [HttpGet("bookings")]
    public async Task<IActionResult> History([FromQuery] int page=1,[FromQuery] int pageSize=20,[FromQuery] BookingStatus? status=null,CancellationToken ct=default)
    {
        if (page is < 1 or > 10000 || pageSize is < 1 or > 100) return Problem("Pagination tidak valid.",statusCode:400);
        var q=db.Bookings.AsNoTracking().Where(x=>x.UserId==Actor);
        if (status is not null) q=q.Where(x=>x.Status==status);
        return Ok(new { total=await q.CountAsync(ct), items=(await q.OrderByDescending(x=>x.CreatedAt).Skip((page-1)*pageSize).Take(pageSize).ToListAsync(ct)).Select(b => BookingService.View(b)) });
    }
    [HttpGet("bookings/{code}")]
    public async Task<IActionResult> Detail(string code,CancellationToken ct)
    {
        var b=await Owned(code,ct);
        if (b is null) return NotFound();
        if (b.Status==BookingStatus.PendingPayment && b.ExpiresAt<=DateTimeOffset.UtcNow) await service.Expire(b.Id,ct);
        var p=await db.Payments.SingleOrDefaultAsync(x=>x.BookingId==b.Id,ct);
        var refund=await db.Refunds.SingleOrDefaultAsync(x=>x.BookingId==b.Id,ct);
        return Ok(BookingService.View(b,p,refund,b.Product=="train"?await seats.ForBooking(b.Id,ct):null));
    }
    [HttpPost("bookings/{code}/cancel")]
    public async Task<IActionResult> Cancel(string code, CancelInput input,CancellationToken ct)
    {
        var b=await Owned(code,ct);
        if (b is null) return NotFound();
        if (input.Reason.Trim().Length<4) return Problem("Isi alasan pembatalan.",statusCode:400);
        try { await service.Cancel(b,input.Reason.Trim(),ct); return Ok(BookingService.View(b)); }
        catch (Rule e) { return Problem(e.Message,statusCode:e.Status); }
    }
    public record RescheduleInput([Required] DateOnly? DepartureDate);
    [HttpPost("bookings/{code}/reschedule")]
    public async Task<IActionResult> Reschedule(string code,RescheduleInput input,CancellationToken ct)
    {
        var b=await Owned(code,ct);
        if(b is null)return NotFound();
        try { var selected=await service.Reschedule(b,input.DepartureDate!.Value,ct); return Ok(BookingService.View(b,seats:selected)); }
        catch(Rule e){return Problem(e.Message,statusCode:e.Status);}
    }
    [HttpGet("bookings/{code}/review-eligibility")]
    public async Task<IActionResult> CanReview(string code,CancellationToken ct)
    {
        var b=await Owned(code,ct);
        if(b is null)return NotFound();
        var existing=await db.HotelReviews.AnyAsync(x=>x.BookingId==b.Id,ct);
        return Ok(new {eligible=Reviews.Completed(b,clock.GetUtcNow())&&!existing,alreadyReviewed=existing});
    }
    [HttpGet("bookings/{code}/documents")]
    public async Task<IActionResult> Document(string code,CancellationToken ct)
    {
        var b=await Owned(code,ct);
        if (b is null) return NotFound();
        if (!b.DocumentReady) return Problem("Dokumen belum tersedia.", statusCode:409);
        return Ok(new { b.Code,b.Product,b.Title,b.Option,b.Description,b.TravelerName,b.ProviderReference,b.IssuedAt, seats=b.Product=="train"?await seats.ForBooking(b.Id,ct):null,demo=payments.Demo });
    }
    [HttpPost("bookings/{code}/payments")]
    public async Task<IActionResult> CreatePayment(string code,[FromHeader(Name="Idempotency-Key")] string? key,CancellationToken ct)
    {
        var b=await Owned(code,ct);
        if (b is null) return NotFound();
        try { var p=await payments.Create(b,BookingService.Idempotency(key),ct); return Ok(Payments.View(p,b)); }
        catch (Rule e) { return Problem(e.Message,statusCode:e.Status); }
    }
    [HttpGet("payments/{id:guid}")]
    public async Task<IActionResult> Payment(Guid id,CancellationToken ct)
    {
        var x=await (from p in db.Payments join b in db.Bookings on p.BookingId equals b.Id where p.Id==id && b.UserId==Actor select new { p,b }).SingleOrDefaultAsync(ct);
        if (x is null) return NotFound();
        if (x.b.Status==BookingStatus.PendingPayment && x.b.ExpiresAt<=DateTimeOffset.UtcNow) await service.Expire(x.b.Id,ct);
        return Ok(Payments.View(x.p,x.b));
    }
    public record SimulateInput([Required,RegularExpression("^(SUCCEEDED|FAILED)$")] string Status);
    [HttpPost("payments/{id:guid}/simulate")]
    public async Task<IActionResult> Simulate(Guid id, SimulateInput input, CancellationToken ct)
    {
        if (!payments.Demo || !environment.IsDevelopment()) return NotFound();
        var x=await (from p in db.Payments.AsNoTracking() join b in db.Bookings.AsNoTracking() on p.BookingId equals b.Id where p.Id==id && b.UserId==Actor select new { p,b }).SingleOrDefaultAsync(ct);
        if (x is null) return NotFound();
        try { await payments.Apply(new("demo-"+id.ToString("N")+"-"+input.Status,id,x.b.Code,x.p.Amount,x.p.Currency,input.Status),ct); return Ok(); }
        catch (Rule e) { return Problem(e.Message,statusCode:e.Status); }
    }
    [HttpPost("webhooks/payments/sandbox"), AllowAnonymous, RequestSizeLimit(8192)]
    public async Task<IActionResult> Webhook(CancellationToken ct)
    {
        if (!payments.Demo) return NotFound();
        try
        {
            using var stream=new MemoryStream(); await Request.Body.CopyToAsync(stream,ct); var raw=stream.ToArray();
            payments.Verify(raw,Request.Headers["X-Jelajah-Timestamp"],Request.Headers["X-Jelajah-Signature"]);
            var e=JsonSerializer.Deserialize<GatewayPayload>(raw,JsonSerializerOptions.Web);
            if (e is null || !TryValidateModel(e) || e.PaymentId==Guid.Empty) return ValidationProblem();
            await payments.Apply(e,ct); return Ok();
        }
        catch (JsonException) { return Problem("Payload tidak valid.",statusCode:400); }
        catch (Rule e) { return Problem(e.Message,statusCode:e.Status); }
    }
}
