using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Jelajah.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Jelajah.Api;

[ApiController, Route("api/v1")]
public sealed class AuthController(JelajahDb db, IPasswordHasher<Account> passwords, TimeProvider clock, IWebHostEnvironment environment, Notifications notifications) : ControllerBase
{
    const string RefreshCookie = "jelajah_refresh";
    public record Registration([Required, StringLength(100, MinimumLength = 2)] string Name, [Required, EmailAddress, StringLength(254)] string Email, [Required, StringLength(128, MinimumLength = 10)] string Password);
    public record Login([Required, EmailAddress, StringLength(254)] string Email, [Required, StringLength(128)] string Password);
    public record Profile([Required, StringLength(100, MinimumLength = 2)] string Name, [StringLength(32), RegularExpression(@"^[0-9+ ()-]*$")] string? Phone);
    public record Forgot([Required, EmailAddress, StringLength(254)] string Email);
    public record Reset([Required, StringLength(96, MinimumLength = 32)] string Token, [Required, StringLength(128, MinimumLength = 10)] string Password);
    public record VerifyEmail([Required, StringLength(64, MinimumLength = 64)] string Token);
    public static object Public(Account u) => new { u.Id, u.Name, u.Email, u.Phone, u.Role, emailVerified = u.EmailVerifiedAt is not null };
    DateTimeOffset Now => clock.GetUtcNow();
    static string Token() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    CookieOptions RefreshOptions() => new() { HttpOnly = true, SameSite = SameSiteMode.Strict, Secure = Request.IsHttps || !environment.IsDevelopment(), Path = "/api/v1/auth", MaxAge = TimeSpan.FromDays(7) };

    [HttpPost("auth/register"), EnableRateLimiting("auth")]
    public async Task<IActionResult> Register(Registration input, CancellationToken ct)
    {
        var name = input.Name.Trim(); var email = input.Email.Trim().ToLowerInvariant();
        if (name.Length < 2) return Problem("Nama minimal dua karakter.", statusCode: 400);
        if (await db.Accounts.AnyAsync(u => u.Email == email, ct)) return Problem("Email sudah terdaftar.", statusCode: 409);
        var u = new Account { Name = name, Email = email };
        u.PasswordHash = passwords.HashPassword(u, input.Password);
        db.Accounts.Add(u);
        try { await SignIn(u, ct); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }) { return Problem("Email sudah terdaftar.", statusCode: 409); }
        return StatusCode(201, Public(u));
    }

    [HttpPost("auth/login"), EnableRateLimiting("auth")]
    public async Task<IActionResult> SignInUser(Login input, CancellationToken ct)
    {
        var email = input.Email.Trim().ToLowerInvariant();
        var u = await db.Accounts.SingleOrDefaultAsync(x => x.Email == email, ct);
        if (u is null || passwords.VerifyHashedPassword(u, u.PasswordHash, input.Password) == PasswordVerificationResult.Failed)
            return Problem("Email atau kata sandi salah.", statusCode: 401);
        await SignIn(u, ct);
        return Ok(Public(u));
    }

    async Task SignIn(Account u, CancellationToken ct)
    {
        var token = Token(); var key = Hash(token);
        db.Sessions.Add(new Session { Id = key, UserId = u.Id, ExpiresAt = Now.AddDays(7) });
        await db.SaveChangesAsync(ct);
        Response.Cookies.Append(RefreshCookie, token, RefreshOptions());
        var identity = new ClaimsIdentity([new(ClaimTypes.NameIdentifier, u.Id), new(ClaimTypes.Name, u.Name), new(ClaimTypes.Role, u.Role), new("sid", key)], CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity), new AuthenticationProperties { IsPersistent = true, ExpiresUtc = Now.AddMinutes(45) });
    }

    [HttpPost("auth/refresh"), EnableRateLimiting("session")]
    public async Task<IActionResult> Refresh(CancellationToken ct)
    {
        if (!Request.Cookies.TryGetValue(RefreshCookie, out var token)) return Unauthorized();
        var hash = Hash(token); var now = Now;
        var s = await db.Sessions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == hash && !x.IsReset && !x.IsVerification && x.ExpiresAt > now, ct);
        if (s is null || await db.Sessions.Where(x => x.Id == hash).ExecuteDeleteAsync(ct) != 1) return Unauthorized();
        var u = await db.Accounts.FindAsync([s.UserId], ct);
        if (u is null) return Unauthorized();
        await SignIn(u, ct);
        return Ok(Public(u));
    }

    [HttpPost("auth/logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        var keys = new[] { User.FindFirstValue("sid"), Request.Cookies.TryGetValue(RefreshCookie, out var token) ? Hash(token) : null }.OfType<string>().ToArray();
        await db.Sessions.Where(x => keys.Contains(x.Id) && !x.IsReset && !x.IsVerification).ExecuteDeleteAsync(ct);
        Response.Cookies.Delete(RefreshCookie, RefreshOptions());
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    [HttpPost("auth/forgot-password"), EnableRateLimiting("auth")]
    public async Task<IActionResult> ForgotPassword(Forgot input, CancellationToken ct)
    {
        if (!notifications.HasDelivery) return Problem("Pengiriman email belum dikonfigurasi.", statusCode: 503);
        var user = await db.Accounts.SingleOrDefaultAsync(x => x.Email == input.Email.Trim().ToLowerInvariant(), ct);
        if (user is not null)
        {
            var token = Token();
            db.Sessions.Add(new Session { Id = Hash(token), UserId = user.Id, IsReset = true, ExpiresAt = Now.AddMinutes(20) });
            notifications.Reset(user.Email, token);
            await db.SaveChangesAsync(ct);
        }
        return Accepted(new { message = "Jika akun terdaftar, tautan akan dikirim." });
    }

    [HttpPost("auth/reset-password"), EnableRateLimiting("auth")]
    public async Task<IActionResult> ResetPassword(Reset input, CancellationToken ct)
    {
        var hash = Hash(input.Token); var now = Now;
        var s = await db.Sessions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == hash && x.IsReset && x.ExpiresAt > now, ct);
        if (s is null) return Problem("Tautan tidak valid atau kedaluwarsa.", statusCode: 400);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.Sessions.Where(x => x.UserId == s.UserId && x.Id == hash).ExecuteDeleteAsync(ct) != 1)
            return Problem("Tautan tidak valid atau kedaluwarsa.", statusCode: 400);
        var u = await db.Accounts.SingleAsync(x => x.Id == s.UserId, ct);
        u.PasswordHash = passwords.HashPassword(u, input.Password);
        await db.Sessions.Where(x => x.UserId == u.Id).ExecuteDeleteAsync(ct);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return NoContent();
    }

    [Authorize, HttpPost("auth/email/send-verification"), EnableRateLimiting("auth")]
    public async Task<IActionResult> SendVerification(CancellationToken ct)
    {
        if (!notifications.HasDelivery) return Problem("Pengiriman email belum dikonfigurasi.",statusCode:503);
        var id=User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var now=Now;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"email:" + id}, 0))",ct);
        var user=await db.Accounts.SingleAsync(x=>x.Id==id,ct);
        if(user.EmailVerifiedAt is not null) return Accepted(new { message="Email sudah terverifikasi." });
        if(await db.Sessions.AnyAsync(x=>x.UserId==id&&x.IsVerification&&x.ExpiresAt>now.AddMinutes(19),ct))
            return Accepted(new { message="Tautan baru saja dikirim." });
        await db.Sessions.Where(x=>x.UserId==id&&x.IsVerification).ExecuteDeleteAsync(ct);
        var token=Token();
        db.Sessions.Add(new Session {Id=Hash(token),UserId=id,IsVerification=true,ExpiresAt=now.AddMinutes(20)});
        notifications.VerifyEmail(user.Email,token);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        return Accepted(new { message="Tautan verifikasi dikirim." });
    }

    [HttpPost("auth/email/verify"), EnableRateLimiting("auth")]
    public async Task<IActionResult> ConfirmEmail(VerifyEmail input,CancellationToken ct)
    {
        var hash=Hash(input.Token);var now=Now;
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var match=await db.Sessions.Where(x=>x.Id==hash&&x.IsVerification&&x.ExpiresAt>now).Select(x=>x.UserId).SingleOrDefaultAsync(ct);
        if(match is null)return Problem("Tautan tidak valid atau kedaluwarsa.",statusCode:400);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"email:" + match}, 0))",ct);
        if(await db.Sessions.Where(x=>x.Id==hash&&x.IsVerification&&x.ExpiresAt>now).ExecuteDeleteAsync(ct)!=1)
            return Problem("Tautan tidak valid atau kedaluwarsa.",statusCode:400);
        await db.Accounts.Where(x=>x.Id==match&&x.EmailVerifiedAt==null).ExecuteUpdateAsync(x=>x.SetProperty(u=>u.EmailVerifiedAt,now),ct);
        await tx.CommitAsync(ct);return NoContent();
    }

    [Authorize, HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken ct)
        => Ok(Public(await db.Accounts.SingleAsync(a => a.Id == User.FindFirstValue(ClaimTypes.NameIdentifier), ct)));

    [Authorize, HttpPatch("me")]
    public async Task<IActionResult> Update(Profile input, CancellationToken ct)
    {
        if (input.Name.Trim().Length < 2) return Problem("Nama minimal dua karakter.", statusCode: 400);
        var u = await db.Accounts.SingleAsync(a => a.Id == User.FindFirstValue(ClaimTypes.NameIdentifier), ct);
        u.Name = input.Name.Trim(); u.Phone = input.Phone?.Trim() ?? "";
        await db.SaveChangesAsync(ct);
        return Ok(Public(u));
    }
}
