using System.Net;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Jelajah.Api;
using Jelajah.Infrastructure;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("Jelajah") ?? throw new InvalidOperationException("ConnectionStrings:Jelajah is required.");
builder.Services.AddDbContext<JelajahDb>(o => o.UseNpgsql(connection, npgsql => npgsql.MigrationsAssembly(typeof(Program).Assembly.FullName)));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPasswordHasher<Account>, PasswordHasher<Account>>();
builder.Services.AddScoped<Catalog>();
builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<Payments>();
builder.Services.AddScoped<Notifications>();
builder.Services.AddScoped<RailSeats>();
builder.Services.AddHostedService<ReservationsWorker>();
var keys = builder.Configuration["DataProtection:Path"] ?? Path.Combine(builder.Environment.ContentRootPath, ".keys");
var keyDirectory = OperatingSystem.IsWindows() ? Directory.CreateDirectory(keys) : Directory.CreateDirectory(keys, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
builder.Services.AddDataProtection().SetApplicationName("Jelajah").PersistKeysToFileSystem(keyDirectory);
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.ForwardLimit = 1;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Add(IPAddress.Loopback);
    o.KnownProxies.Add(IPAddress.IPv6Loopback);
});
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper)));
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.Name = "jelajah_session";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    o.ExpireTimeSpan = TimeSpan.FromMinutes(45);
    o.SlidingExpiration = false;
    o.Events.OnValidatePrincipal = async ctx =>
    {
        var key = ctx.Principal?.FindFirstValue("sid");
        var id = ctx.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var db = ctx.HttpContext.RequestServices.GetRequiredService<JelajahDb>();
        if (key is null || !await db.Sessions.AnyAsync(s => s.Id == key && s.UserId == id && !s.IsReset && !s.IsVerification && s.ExpiresAt > DateTimeOffset.UtcNow, ctx.HttpContext.RequestAborted)) ctx.RejectPrincipal();
    };
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("auth", c => RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString() ?? "local", _ => new() { PermitLimit = 25, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("session", c => c.Request.Cookies.TryGetValue("jelajah_refresh", out var token) && token is { Length:64 }
        ? RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString() ?? "local", _ => new() { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) })
        : RateLimitPartition.GetNoLimiter("no-refresh"));
});
var app = builder.Build();
if (!app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Demo:Seed"))
    throw new InvalidOperationException("Sandbox is only supported in Development.");
app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRouting();
app.UseRateLimiter();
app.Use(async (ctx, next) =>
{
    if (!HttpMethods.IsGet(ctx.Request.Method) && !HttpMethods.IsHead(ctx.Request.Method) && !ctx.Request.Path.StartsWithSegments("/api/v1/webhooks") && ctx.Request.Headers["Sec-Fetch-Site"] == "cross-site")
    {
        await Results.Problem("Permintaan lintas situs ditolak.", statusCode: 403).ExecuteAsync(ctx);
        return;
    }
    await next();
});
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", async (JelajahDb db, CancellationToken ct) => await db.Database.CanConnectAsync(ct) ? Results.Ok(new { status = "ok" }) : Results.StatusCode(503));
if (app.Environment.IsDevelopment()) app.MapOpenApi();
if (args.Contains("--migrate") || app.Configuration.GetValue<bool>("Demo:Seed"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<JelajahDb>();
    await db.Database.MigrateAsync();
    if (app.Configuration.GetValue<bool>("Demo:Seed")) await DemoSeed.Run(db, app.Configuration, scope.ServiceProvider.GetRequiredService<IPasswordHasher<Account>>());
    if (args.Contains("--migrate")) return;
}
await app.RunAsync();

public partial class Program;
