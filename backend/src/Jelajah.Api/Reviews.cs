using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Jelajah.Domain;
using Jelajah.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Jelajah.Api;

[ApiController,Route("api/v1")]
public sealed class Reviews(JelajahDb db,TimeProvider clock,BookingService orders):ControllerBase
{
    public static bool Completed(Booking b,DateTimeOffset now) => b.Product=="hotel"&&b.Status==BookingStatus.Issued&&b.HotelId is not null&&b.TravelEnd is {} end
        && now>=new DateTimeOffset(end.ToDateTime(new TimeOnly(12,0)),TimeSpan.FromHours(7));
    public record ReviewInput([Required,StringLength(32)]string BookingCode,[Range(1,5)]int Rating,[Required,StringLength(600,MinimumLength=10)]string Comment);
    [HttpGet("hotels/{id}/reviews")]
    public async Task<IActionResult> List(string id,CancellationToken ct)
    {
        if(!await db.Hotels.AnyAsync(x=>x.Id==id&&x.Active,ct))return NotFound();
        return Ok(await db.HotelReviews.Where(x=>x.HotelId==id).OrderByDescending(x=>x.CreatedAt).Take(30).Select(x=>new {x.Id,x.Rating,x.Comment,x.CreatedAt}).ToListAsync(ct));
    }
    [Authorize,HttpPost("hotels/{id}/reviews")]
    public async Task<IActionResult> Create(string id,ReviewInput input,CancellationToken ct)
    {
        var actor=User.FindFirstValue(ClaimTypes.NameIdentifier);
        var b=await db.Bookings.SingleOrDefaultAsync(x=>x.Code==input.BookingCode&&x.UserId==actor,ct);
        if(b is null)return NotFound();
        if(input.Comment.Trim().Length<10)return Problem("Tulis ulasan minimal 10 karakter.",statusCode:400);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await orders.Lock($"order:{b.Id}",ct);await db.Entry(b).ReloadAsync(ct);
        if(b.HotelId!=id||!Completed(b,clock.GetUtcNow()))return Problem("Ulasan hanya untuk hotel pada pesanan yang sudah selesai.",statusCode:409);
        if(await db.HotelReviews.AnyAsync(x=>x.BookingId==b.Id,ct))return Problem("Pesanan ini sudah diulas.",statusCode:409);
        var item=new HotelReview {HotelId=id,BookingId=b.Id,Rating=input.Rating,Comment=input.Comment.Trim(),CreatedAt=clock.GetUtcNow()};
        db.HotelReviews.Add(item);
        try {await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);}
        catch(DbUpdateException e) when(e.InnerException is PostgresException {SqlState:PostgresErrorCodes.UniqueViolation}){return Problem("Pesanan ini sudah diulas.",statusCode:409);}
        return Created($"/api/v1/hotels/{id}/reviews",new {item.Id,item.Rating,item.Comment,item.CreatedAt});
    }
    [HttpGet("support")]
    public async Task<IActionResult> Support(CancellationToken ct)
    {
        var s=await db.SupportSettings.FindAsync(["support"],ct)??new SupportSettings();
        return Ok(new {email=s.SupportEmail,message=s.SupportMessage});
    }
}
