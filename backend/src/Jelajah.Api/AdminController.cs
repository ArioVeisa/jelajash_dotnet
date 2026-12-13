using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Jelajah.Domain;
using Jelajah.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Jelajah.Api;

[ApiController, Route("api/v1/admin"), Authorize(Roles="CustomerSupport,OperationsAdmin,FinanceAdmin,SuperAdmin")]
public sealed class AdminController(JelajahDb db, BookingService service, Payments payments, Catalog catalog) : ControllerBase
{
    const string Ops="OperationsAdmin,SuperAdmin";
    const string Finance="FinanceAdmin,SuperAdmin";
    string Actor=>User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    static bool Match(string? term, params string[] values) => string.IsNullOrWhiteSpace(term) || values.Any(v=>v.Contains(term.Trim(),StringComparison.OrdinalIgnoreCase));
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        var pending=await db.Bookings.Where(x=>x.Status==BookingStatus.ConfirmationPending).OrderBy(x=>x.CreatedAt).Take(10).ToListAsync(ct);
        var refundCount=await db.Refunds.CountAsync(x=>x.Status==RefundStatus.Requested,ct);
        var failed=await db.Payments.CountAsync(x=>x.Status==PaymentStatus.Failed,ct);
        var latest=await db.Bookings.OrderByDescending(x=>x.CreatedAt).Take(5).ToListAsync(ct);
        var queue=pending.Select(x=>new WorkItem("P1","Cek penerbitan dokumen",x.Code,"CONFIRMATION_PENDING","bookings",x.Code)).ToList();
        if (User.IsInRole("OperationsAdmin") || User.IsInRole("FinanceAdmin") || User.IsInRole("SuperAdmin"))
        {
            var transactions=await (from p in db.Payments join b in db.Bookings on p.BookingId equals b.Id where p.Status==PaymentStatus.Failed orderby p.CreatedAt select new { p.Id,b.Code }).Take(10).ToListAsync(ct);
            queue.AddRange(transactions.Select(x=>new WorkItem("P1","Cek pembayaran gagal",x.Code,"FAILED","payments",x.Id.ToString())));
        }
        if (User.IsInRole("FinanceAdmin") || User.IsInRole("SuperAdmin"))
        {
            var refunds=await (from r in db.Refunds join b in db.Bookings on r.BookingId equals b.Id where r.Status==RefundStatus.Requested orderby r.CreatedAt select new { r.Id,b.Code }).Take(10).ToListAsync(ct);
            queue.AddRange(refunds.Select(x=>new WorkItem("P2","Tinjau refund",x.Code,"REQUESTED","refunds",x.Id.ToString())));
        }
        return Ok(new { waitingProvider=await db.Bookings.CountAsync(x=>x.Status==BookingStatus.ConfirmationPending,ct), failedPayments=failed, requestedRefunds=refundCount, providerCount=payments.Demo?3:0, queue=queue.Take(10), latest=latest.Select(x=>BookingService.View(x)) });
    }
    public record WorkItem(string Priority,string Title,string Reference,string Status,string Section,string Id);
    [HttpGet("bookings")]
    public async Task<IActionResult> Bookings(string? q, BookingStatus? status, int page=1, int pageSize=30,CancellationToken ct=default)
    {
        if (page is < 1 or > 10000 || pageSize is < 1 or > 100) return Problem("Pagination tidak valid.",statusCode:400);
        var rows=from b in db.Bookings.AsNoTracking() join a in db.Accounts.AsNoTracking() on b.UserId equals a.Id select new { b,a.Name };
        if (status is not null) rows=rows.Where(x=>x.b.Status==status);
        if (!string.IsNullOrWhiteSpace(q)) { var term=q.Trim().ToLowerInvariant(); rows=rows.Where(x=>x.b.Code.ToLower().Contains(term)||x.Name.ToLower().Contains(term)); }
        var list=await rows.OrderByDescending(x=>x.b.CreatedAt).Skip((page-1)*pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new { total=await rows.CountAsync(ct), items=list.Select(x=>new { booking=BookingService.View(x.b),customer=x.Name }) });
    }
    [HttpGet("bookings/{code}")]
    public async Task<IActionResult> Detail(string code,CancellationToken ct)
    {
        var x=await (from b in db.Bookings join a in db.Accounts on b.UserId equals a.Id where b.Code==code select new { b,a.Name }).SingleOrDefaultAsync(ct);
        if (x is null) return NotFound();
        var p=await db.Payments.SingleOrDefaultAsync(xp=>xp.BookingId==x.b.Id,ct);
        return Ok(new { booking=BookingService.View(x.b,p),customer=x.Name, timeline=await db.Audits.Where(a=>a.Entity==code).OrderBy(a=>a.CreatedAt).Take(50).ToListAsync(ct) });
    }
    [HttpPost("bookings/{code}/confirm"),Authorize(Roles=Ops)]
    public async Task<IActionResult> Confirm(string code,CancellationToken ct)
    {
        var b=await db.Bookings.SingleOrDefaultAsync(x=>x.Code==code,ct);
        if (b is null) return NotFound();
        try { return await payments.Confirm(b.Id,Actor,ct)?Ok():Problem("Booking belum siap diterbitkan.",statusCode:409); }
        catch(Rule e){ return Problem(e.Message,statusCode:e.Status); }
    }
    [HttpGet("payments"),Authorize(Roles="OperationsAdmin,FinanceAdmin,SuperAdmin")]
    public async Task<IActionResult> PaymentList(string? q, PaymentStatus? status, CancellationToken ct)
    {
        var rows=from p in db.Payments join b in db.Bookings on p.BookingId equals b.Id select new {p,b};
        if (status is not null) rows=rows.Where(x=>x.p.Status==status);
        if (!string.IsNullOrWhiteSpace(q)) {var term=q.Trim().ToLowerInvariant(); rows=rows.Where(x=>x.b.Code.ToLower().Contains(term)||x.p.Id.ToString().Contains(term));}
        return Ok((await rows.OrderByDescending(x=>x.p.CreatedAt).Take(100).ToListAsync(ct)).Select(x=>Payments.View(x.p,x.b)));
    }
    [HttpGet("payments/{id:guid}"),Authorize(Roles="OperationsAdmin,FinanceAdmin,SuperAdmin")]
    public async Task<IActionResult> PaymentDetail(Guid id,CancellationToken ct)
    {
        var x=await (from p in db.Payments join b in db.Bookings on p.BookingId equals b.Id where p.Id==id select new {p,b}).SingleOrDefaultAsync(ct);
        return x is null?NotFound():Ok(Payments.View(x.p,x.b));
    }
    [HttpPost("payments/{id:guid}/reconcile"),Authorize(Roles="OperationsAdmin,FinanceAdmin,SuperAdmin")]
    public async Task<IActionResult> Reconcile(Guid id,CancellationToken ct)
    {
        if (!payments.Demo) return Problem("Gateway belum dikonfigurasi.",statusCode:503);
        var x=await (from p in db.Payments join b in db.Bookings on p.BookingId equals b.Id where p.Id==id select new {p,b}).SingleOrDefaultAsync(ct);
        if (x is null) return NotFound();
        var gateway=x.p.GatewayReference is not null && await db.Events.AnyAsync(e=>e.Id==x.p.GatewayReference,ct);
        service.Audit(Actor,"PAYMENT_RECONCILED",x.b.Code); await db.SaveChangesAsync(ct);
        return Ok(new { verified=gateway,payment=Payments.View(x.p,x.b) });
    }
    [HttpGet("refunds"),Authorize(Roles=Finance)]
    public async Task<IActionResult> Refunds(string? q,CancellationToken ct)
    {
        var rows=await (from r in db.Refunds join b in db.Bookings on r.BookingId equals b.Id orderby r.CreatedAt descending select new {refund=r,b.Code}).Take(100).ToListAsync(ct);
        return Ok(rows.Where(x=>Match(q,x.Code,x.refund.Id.ToString(),x.refund.Reason)));
    }
    [HttpGet("refunds/{id:guid}"),Authorize(Roles=Finance)]
    public async Task<IActionResult> RefundDetail(Guid id,CancellationToken ct)
    {
        var r=await (from x in db.Refunds join b in db.Bookings on x.BookingId equals b.Id where x.Id==id select new {refund=x,b.Code}).SingleOrDefaultAsync(ct);
        return r is null?NotFound():Ok(r);
    }
    public record Review(bool Approved,[Required,StringLength(240,MinimumLength=4)] string Reason);
    [HttpPost("refunds/{id:guid}/review"),Authorize(Roles=Finance)]
    public async Task<IActionResult> ReviewRefund(Guid id,Review input,CancellationToken ct)
    {
        var r=await db.Refunds.FindAsync([id],ct);
        if (r is null) return NotFound();
        if(input.Reason.Trim().Length<4) return Problem("Isi alasan keputusan.",statusCode:400);
        try {await payments.ReviewRefund(r,input.Approved,input.Reason.Trim(),Actor,ct); return Ok(r);}
        catch(Rule e){return Problem(e.Message,statusCode:e.Status);}
    }
    [HttpPost("/api/v1/payments/{id:guid}/refunds"),Authorize(Roles=Finance)]
    public async Task<IActionResult> RefundPayment(Guid id,Review input,CancellationToken ct)
    {
        var r=await db.Refunds.SingleOrDefaultAsync(x=>x.PaymentId==id,ct);
        return r is null?Problem("Pembatalan harus diajukan terlebih dahulu.",statusCode:409):await ReviewRefund(r.Id,input,ct);
    }

    [HttpGet("hotels"),Authorize(Roles=Ops)]
    public async Task<IActionResult> Hotels(string? q,CancellationToken ct) => Ok((await db.Hotels.OrderBy(x=>x.Name).Take(100).ToListAsync(ct)).Where(x=>Match(q,x.Name,x.City,x.Area)));
    [HttpGet("hotels/{id}"),Authorize(Roles=Ops)]
    public async Task<IActionResult> Hotel(string id,CancellationToken ct) => await db.Hotels.FindAsync([id],ct) is { } v?Ok(v):NotFound();
    [HttpPost("hotels"), HttpPut("hotels/{id}"),Authorize(Roles=Ops)]
    public async Task<IActionResult> HotelSave(Hotel input,string? id,CancellationToken ct)
    {
        if (!Key(input.Id) || id is not null && id!=input.Id || !Text(input.Name,100) || !Text(input.City,100) || !Text(input.Area,100) || !Text(input.Address,240) || !Text(input.Facilities,300) || input.Rating is <0 or >10 || !Photo(input.Photo)) return Problem("Data hotel tidak valid.",statusCode:400);
        var old=await db.Hotels.FindAsync([input.Id],ct);
        return await Save(old,input,input.Id,"HOTEL",id,ct);
    }
    [HttpGet("room-types"),Authorize(Roles=Ops)]
    public async Task<IActionResult> Rooms(string? q,CancellationToken ct) => Ok((await db.Rooms.OrderBy(x=>x.HotelId).Take(100).ToListAsync(ct)).Where(x=>Match(q,x.Name,x.HotelId)));
    [HttpGet("room-types/{id}"),Authorize(Roles=Ops)]
    public async Task<IActionResult> Room(string id,CancellationToken ct) => await db.Rooms.FindAsync([id],ct) is { } v?Ok(v):NotFound();
    [HttpPost("room-types"),HttpPut("room-types/{id}"),Authorize(Roles=Ops)]
    public async Task<IActionResult> RoomSave(Room input,string? id,CancellationToken ct)
    {
        if (!Key(input.Id) || id is not null && id!=input.Id || !Text(input.Name,100) || !Key(input.HotelId) || input.Guests is <1 or >12 || !Price(input.NightlyRate) || !Photo(input.Photo) || !await db.Hotels.AnyAsync(x=>x.Id==input.HotelId,ct)) return Problem("Data kamar tidak valid.",statusCode:400);
        var old=await db.Rooms.FindAsync([input.Id],ct);
        if(old is not null && old.HotelId!=input.HotelId) return Problem("Properti kamar tidak dapat diubah.",statusCode:400);
        return await Save(old,input,input.Id,"ROOM",id,ct);
    }
    [HttpGet("inventory"),Authorize(Roles=Ops)]
    public async Task<IActionResult> InventoryList(string? roomId,DateOnly? date,CancellationToken ct)
    {
        var day=date??catalog.Today.AddDays(3);
        var rooms=await db.Rooms.Where(x=>roomId==null||x.Id==roomId).OrderBy(x=>x.HotelId).Take(60).ToListAsync(ct);
        var rows=await db.Inventory.Where(x=>x.Product=="hotel"&&x.Date==day).ToDictionaryAsync(x=>x.OfferId,ct);
        return Ok(rooms.Select(r=>rows.GetValueOrDefault(r.Id)??new Inventory {Id=Catalog.Key("hotel",r.Id,day),Product="hotel",OfferId=r.Id,Date=day,Capacity=Catalog.Capacity("hotel"),UnitPrice=r.NightlyRate}));
    }
    public record Stock(string RoomId,DateOnly Date,int Capacity,long UnitPrice);
    [HttpPut("inventory"),Authorize(Roles=Ops)]
    public async Task<IActionResult> UpdateInventory(Stock input,CancellationToken ct)
    {
        try { catalog.Date(input.Date); } catch(Rule e) { return Problem(e.Message,statusCode:e.Status); }
        if (input.Capacity is <0 or >5000 || !Price(input.UnitPrice) || !await db.Rooms.AnyAsync(x=>x.Id==input.RoomId,ct)) return Problem("Inventori tidak valid.",statusCode:400);
        var key=Catalog.Key("hotel",input.RoomId,input.Date);
        await using var tx=await db.Database.BeginTransactionAsync(ct); await service.Lock(key,ct);
        var r=await db.Inventory.FindAsync([key],ct);
        if (r is null) { r=new Inventory { Id=key,Product="hotel",OfferId=input.RoomId,Date=input.Date }; db.Inventory.Add(r); }
        if (input.Capacity<r.Used) return Problem("Stok tidak boleh kurang dari terjual atau hold.",statusCode:409);
        r.Capacity=input.Capacity;r.UnitPrice=input.UnitPrice;
        service.Audit(Actor,"INVENTORY_UPDATED",key);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Ok(r);
    }
    [HttpGet("promotions"),Authorize(Roles=Ops)]
    public async Task<IActionResult> Promotions(string? q,CancellationToken ct) => Ok((await db.Promotions.OrderBy(x=>x.Id).Take(100).ToListAsync(ct)).Where(x=>Match(q,x.Id,x.Name)));
    [HttpGet("promotions/{id}"),Authorize(Roles=Ops)]
    public async Task<IActionResult> Promotion(string id,CancellationToken ct) => await db.Promotions.FindAsync([id],ct) is { } v?Ok(v):NotFound();
    [HttpPost("promotions"),HttpPut("promotions/{id}"),Authorize(Roles=Ops)]
    public async Task<IActionResult> PromoSave(Promotion input,string? id,CancellationToken ct)
    {
        if (!Key(input.Id) || input.Id!=input.Id.ToUpperInvariant() || id is not null && id!=input.Id || !Text(input.Name,100) || input.Product is not("train" or "hotel") || input.Percent is <1 or >100 || !Price(input.Cap) || input.Ends<input.Starts) return Problem("Data promo tidak valid.",statusCode:400);
        var old=await db.Promotions.FindAsync([input.Id],ct);
        return await Save(old,input,input.Id,"PROMOTION",id,ct);
    }
    [HttpGet("stations"),Authorize(Roles=Ops)]
    public async Task<IActionResult> Stations(string? q,CancellationToken ct) => Ok((await db.Stations.OrderBy(x=>x.Id).Take(100).ToListAsync(ct)).Where(x=>Match(q,x.Id,x.Name,x.City)));
    [HttpGet("stations/{id}"),Authorize(Roles=Ops)]
    public async Task<IActionResult> Station(string id,CancellationToken ct) => await db.Stations.FindAsync([id],ct) is { } v?Ok(v):NotFound();
    [HttpPost("stations"),HttpPut("stations/{id}"),Authorize(Roles=Ops)]
    public async Task<IActionResult> StationSave(Station input,string? id,CancellationToken ct)
    {
        if(input.Id is not {Length:>=2 and <=6}||!input.Id.All(char.IsAsciiLetterUpper)|| id is not null && id!=input.Id || !Text(input.Name,100) || !Text(input.City,100)) return Problem("Data stasiun tidak valid.",statusCode:400);
        var old=await db.Stations.FindAsync([input.Id],ct);
        return await Save(old,input,input.Id,"STATION",id,ct);
    }
    [HttpGet("providers"),Authorize(Roles=Ops)]
    public IActionResult Providers()=>Ok(ProviderRows());
    object[] ProviderRows()=>new[] {"Kereta","Hotel","Pembayaran"}.Select((n,i)=>(object)new { id=new[]{"train","hotel","sandbox"}[i],name=n, environment="Sandbox lokal",status=payments.Demo?"Aktif":"Belum dikonfigurasi" }).ToArray();
    [HttpGet("providers/{id}"),Authorize(Roles=Ops)]
    public async Task<IActionResult> Provider(string id,CancellationToken ct)
    {
        if(id is not("train" or "hotel" or "sandbox")) return NotFound();
        var log=await db.Audits.Where(x=>id=="sandbox" ? x.Action.StartsWith("PAYMENT_") : x.Action=="DOCUMENT_ISSUED").OrderByDescending(x=>x.CreatedAt).Take(20).ToListAsync(ct);
        return Ok(new { id, environment="Sandbox lokal",status=payments.Demo?"Aktif":"Belum dikonfigurasi",log });
    }
    [HttpGet("audit-logs"),Authorize(Roles="OperationsAdmin,FinanceAdmin,SuperAdmin")]
    public async Task<IActionResult> Audits(string? q,CancellationToken ct)
    {
        var a=db.Audits.AsNoTracking();
        if(!string.IsNullOrWhiteSpace(q)){var term=q.Trim().ToLowerInvariant();a=a.Where(x=>x.Action.ToLower().Contains(term)||x.Entity.ToLower().Contains(term)||x.Actor.ToLower().Contains(term));}
        return Ok(await a.OrderByDescending(x=>x.CreatedAt).Take(100).ToListAsync(ct));
    }
    [HttpGet("audit-logs/{id:long}"),Authorize(Roles="OperationsAdmin,FinanceAdmin,SuperAdmin")]
    public async Task<IActionResult> AuditDetail(long id,CancellationToken ct)=>await db.Audits.FindAsync([id],ct) is { } v?Ok(v):NotFound();
    [HttpGet("users"),Authorize(Roles="SuperAdmin")]
    public async Task<IActionResult> Users(string? q,CancellationToken ct)
    {
        var a=db.Accounts.AsNoTracking();if(!string.IsNullOrWhiteSpace(q)) {var term=q.Trim().ToLowerInvariant();a=a.Where(x=>x.Email.ToLower().Contains(term)||x.Name.ToLower().Contains(term));}
        return Ok((await a.OrderBy(x=>x.Email).Take(100).ToListAsync(ct)).Select(AuthController.Public));
    }
    [HttpGet("users/{id}"),Authorize(Roles="SuperAdmin")]
    public async Task<IActionResult> UserDetail(string id,CancellationToken ct)=>await db.Accounts.FindAsync([id],ct) is { } v?Ok(AuthController.Public(v)):NotFound();
    public record RoleInput(string Role);
    [HttpPut("users/{id}"),Authorize(Roles="SuperAdmin")]
    public async Task<IActionResult> UserRole(string id,RoleInput input,CancellationToken ct)
    {
        if (id==Actor || input.Role is not("Customer" or "CustomerSupport" or "OperationsAdmin" or "FinanceAdmin" or "SuperAdmin")) return Problem("Perubahan peran tidak valid.",statusCode:400);
        var v=await db.Accounts.FindAsync([id],ct); if(v is null)return NotFound();
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        v.Role=input.Role; await db.Sessions.Where(x=>x.UserId==id).ExecuteDeleteAsync(ct);
        service.Audit(Actor,"ROLE_UPDATED",id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Ok(AuthController.Public(v));
    }
    object SettingsView(SupportSettings s)=>new { timeZone="Asia/Jakarta",currency="IDR",environment=payments.Demo?"Sandbox":"Belum dikonfigurasi",s.SupportEmail,s.SupportMessage };
    [HttpGet("settings"),Authorize(Roles="SuperAdmin")]
    public async Task<IActionResult> Settings(CancellationToken ct)=>Ok(SettingsView(await db.SupportSettings.FindAsync(["support"],ct)??new SupportSettings()));
    public record SettingsInput([StringLength(254)]string? SupportEmail,[Required,StringLength(260,MinimumLength=3)]string SupportMessage);
    [HttpPut("settings"),Authorize(Roles="SuperAdmin")]
    public async Task<IActionResult> SettingsSave(SettingsInput input,CancellationToken ct)
    {
        var email=input.SupportEmail?.Trim()??"";var message=input.SupportMessage.Trim();
        if(message.Length<3||email.Length>0&&(!new EmailAddressAttribute().IsValid(email)||email.Any(c=>char.IsWhiteSpace(c)||c is '?' or '#' or ':' or '%')))
            return Problem("Email kontak atau pesan dukungan tidak valid.",statusCode:400);
        await using var tx=await db.Database.BeginTransactionAsync(ct);await service.Lock("settings:support",ct);
        var s=await db.SupportSettings.FindAsync(["support"],ct);
        if(s is null){s=new SupportSettings();db.SupportSettings.Add(s);}
        s.SupportEmail=email;s.SupportMessage=message;
        service.Audit(Actor,"SETTINGS_UPDATED",s.Id);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return Ok(SettingsView(s));
    }

    static bool Key(string? x)=>x is {Length:>=2 and <=80}&&x.All(c=>char.IsAsciiLetterOrDigit(c)||c=='-');
    static bool Text(string? x,int max)=>!string.IsNullOrWhiteSpace(x)&&x.Length<=max;
    static bool Price(long x)=>x is >0 and <=100000000;
    static bool Photo(string? p)=>p is "stay1" or "stay2" or "stay3" or "stay5";
    async Task<IActionResult> Save<T>(T? old,T input,string key,string name,string? id,CancellationToken ct) where T:class
    {
        if(id is null&&old is not null)return Problem("ID sudah digunakan.",statusCode:409);
        if(id is not null&&old is null)return NotFound();
        if(old is null)db.Set<T>().Add(input);else db.Entry(old).CurrentValues.SetValues(input);
        service.Audit(Actor,name+(old is null?"_CREATED":"_UPDATED"),key);
        try { await db.SaveChangesAsync(ct); } catch(DbUpdateException e) when(e.InnerException is Npgsql.PostgresException {SqlState:Npgsql.PostgresErrorCodes.UniqueViolation}) {return Problem("ID sudah digunakan.",statusCode:409);}
        return Ok(input);
    }
}
