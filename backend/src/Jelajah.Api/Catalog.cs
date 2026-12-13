using Jelajah.Domain;
using Jelajah.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Jelajah.Api;

public sealed record Offer(string Product, string OfferId, string Title, string Option, string Description, string Policy, int Units, long Subtotal, long Tax, long Fee, long Discount, long Total, int Available, DateTimeOffset? CancelUntil, string[] InventoryKeys);
public sealed record TrainQuery(string? Origin, string? Destination, DateOnly? DepartureDate, int Passengers = 1, string? Class = null, long? MaxPrice = null, string? Time = null, string? Sort = null);
public sealed record HotelQuery(string? City, DateOnly? CheckIn, DateOnly? CheckOut, int Guests = 2, int Rooms = 1, long? MaxPrice = null, decimal? MinRating = null, string? Facility = null, string? Sort = null);
public sealed record Selection(string? ScheduleId, string? Class, DateOnly? DepartureDate, int Passengers, string? HotelId, string? RoomId, DateOnly? CheckIn, DateOnly? CheckOut, int Guests, int Rooms, string? PromoCode);
public sealed class Rule(string message, int status = 400) : Exception(message) { public int Status { get; } = status; }

public sealed class Catalog(JelajahDb db, TimeProvider clock)
{
    static readonly TimeSpan Jakarta = TimeSpan.FromHours(7);
    public DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(Jakarta).DateTime);
    public static string TrainKey(string schedule, string @class) => schedule + ":" + @class;
    public static string Key(string product, string offer, DateOnly date) => $"{product}:{offer}:{date:yyyy-MM-dd}";
    public DateOnly Date(DateOnly? date)
    {
        if (date is null || date < Today || date > Today.AddDays(90)) throw new Rule("Pilih tanggal dalam 90 hari ke depan.");
        return date.Value;
    }
    public (DateOnly Start, DateOnly End) Stay(DateOnly? a, DateOnly? b)
    {
        var start = Date(a); var end = Date(b);
        if (end <= start || end.DayNumber - start.DayNumber > 14) throw new Rule("Pilih 1 hingga 14 malam.");
        return (start, end);
    }
    public static void Count(int n, int max, string message) { if (n < 1 || n > max) throw new Rule(message); }
    public static (DateTimeOffset Departure, DateTimeOffset Arrival) TravelTimes(Schedule s, DateOnly day)
    {
        var depart = new DateTimeOffset(day.ToDateTime(s.Departs), Jakarta);
        return (depart.ToUniversalTime(), depart.AddMinutes(s.DurationMinutes).ToUniversalTime());
    }
    public async Task<Offer> Quote(string product, Selection s, CancellationToken ct)
    {
        if (product == "train")
        {
            var day = Date(s.DepartureDate);
            Count(s.Passengers, 6, "Jumlah penumpang 1 hingga 6.");
            if (s.Class is not ("economy" or "executive")) throw new Rule("Pilih kelas kereta.");
            var schedule = await db.Schedules.FindAsync([s.ScheduleId ?? ""], ct) ?? throw new Rule("Jadwal tidak ditemukan.", 404);
            var time = TravelTimes(schedule, day);
            if (time.Departure <= clock.GetUtcNow().AddMinutes(15)) throw new Rule("Jadwal sudah terlalu dekat dengan keberangkatan.", 409);
            var offer = TrainKey(schedule.Id, s.Class); var key = Key(product, offer, day);
            var stock = await db.Inventory.FindAsync([key], ct);
            var price = stock?.UnitPrice ?? (s.Class == "economy" ? schedule.Economy : schedule.Executive);
            var subtotal = price * s.Passengers; var fee = 5000L;
            var discount = await Discount(product, s.PromoCode, subtotal, ct);
            var cities = await db.Stations.Where(x => x.Id == schedule.Origin || x.Id == schedule.Destination).ToDictionaryAsync(x => x.Id, ct);
            if (cities.Count != 2 || cities.Values.Any(x => !x.Active)) throw new Rule("Stasiun tidak tersedia.", 409);
            var from = cities[schedule.Origin]; var to = cities[schedule.Destination];
            int available = stock?.Available ?? Capacity(product);
            return new(product, offer, schedule.Name, s.Class == "economy" ? "Ekonomi" : "Eksekutif", $"{day:dd/MM/yyyy} · {from.Name} {time.Departure.ToOffset(Jakarta):HH:mm} ke {to.Name} {time.Arrival.ToOffset(Jakarta):HH:mm}", "Pembatalan sandbox sampai 24 jam sebelum berangkat.", s.Passengers, subtotal, 0, fee, discount, subtotal + fee - discount, available, time.Departure.AddDays(-1), [key]);
        }
        if (product != "hotel") throw new Rule("Jenis produk tidak valid.");
        var (start,end) = Stay(s.CheckIn, s.CheckOut);
        Count(s.Guests, 12, "Jumlah tamu 1 hingga 12."); Count(s.Rooms, 4, "Jumlah kamar 1 hingga 4.");
        var hotel = await db.Hotels.FirstOrDefaultAsync(x => x.Id == s.HotelId && x.Active, ct) ?? throw new Rule("Hotel tidak ditemukan.", 404);
        var room = await db.Rooms.FirstOrDefaultAsync(x => x.HotelId == hotel.Id && x.Id == s.RoomId && x.Active, ct) ?? throw new Rule("Kamar tidak ditemukan.", 404);
        if (s.Guests > room.Guests * s.Rooms) throw new Rule("Jumlah tamu melebihi kapasitas kamar.");
        var rows = await db.Inventory.Where(x => x.Product == "hotel" && x.OfferId == room.Id && x.Date >= start && x.Date < end).ToDictionaryAsync(x => x.Date, ct);
        var days = Enumerable.Range(0, end.DayNumber - start.DayNumber).Select(start.AddDays).ToArray();
        var keys = days.Select(d => Key(product, room.Id, d)).ToArray();
        var basePrice = days.Sum(d => rows.GetValueOrDefault(d)?.UnitPrice ?? room.NightlyRate) * s.Rooms;
        var tax = basePrice * 10 / 100;
        var hotelDiscount = await Discount(product, s.PromoCode, basePrice, ct);
        var cancelBy = new DateTimeOffset(start.ToDateTime(new TimeOnly(18, 0)), Jakarta).AddDays(-2).ToUniversalTime();
        return new(product, room.Id, hotel.Name, room.Name, $"{start:dd/MM/yyyy} – {end:dd/MM/yyyy} · {s.Guests} tamu, {s.Rooms} kamar · {hotel.City}", room.Refundable ? $"Bebas batal sebelum {cancelBy.ToOffset(Jakarta):dd/MM/yyyy HH:mm} WIB." : "Tidak dapat dikembalikan.", s.Rooms, basePrice, tax, 0, hotelDiscount, basePrice + tax - hotelDiscount, days.Min(d => rows.GetValueOrDefault(d)?.Available ?? Capacity(product)), room.Refundable ? cancelBy : null, keys);
    }
    async Task<long> Discount(string product, string? code, long subtotal, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code)) return 0;
        var key = code.Trim().ToUpperInvariant(); var day = Today;
        var p = await db.Promotions.SingleOrDefaultAsync(x => x.Id == key && x.Active && x.Starts <= day && x.Ends >= day && x.Product == product, ct) ?? throw new Rule("Kode promo tidak berlaku.");
        return Math.Min(subtotal * p.Percent / 100, p.Cap);
    }
    public static int Capacity(string product) => product == "train" ? 40 : 10;
}

[ApiController, Route("api/v1")]
public sealed class CatalogController(JelajahDb db, Catalog catalog, IConfiguration config) : ControllerBase
{
    [HttpGet("config")]
    public IActionResult Config() => Ok(new { demo = config.GetValue<bool>("Demo:Seed"), today = catalog.Today, currency = "IDR" });

    [HttpGet("train-stations")]
    public async Task<IActionResult> Stations(string? q, CancellationToken ct)
    {
        var query = db.Stations.AsNoTracking().Where(x => x.Active);
        if (!string.IsNullOrWhiteSpace(q)) { var term = q.Trim().ToLowerInvariant(); query = query.Where(x => x.Name.ToLower().Contains(term) || x.Id.ToLower().Contains(term) || x.City.ToLower().Contains(term)); }
        return Ok(await query.OrderBy(x => x.Name).Take(40).ToListAsync(ct));
    }
    [HttpGet("hotel-cities")]
    public async Task<IActionResult> Cities(CancellationToken ct) => Ok(await db.Hotels.Where(h => h.Active).Select(h => h.City).Distinct().OrderBy(x => x).ToListAsync(ct));

    [HttpGet("trains/search")]
    public async Task<IActionResult> Trains([FromQuery] TrainQuery query, CancellationToken ct)
    {
        try
        {
            var day = catalog.Date(query.DepartureDate); Catalog.Count(query.Passengers, 6, "Jumlah penumpang 1 hingga 6.");
            var origin = query.Origin?.Trim().ToUpperInvariant(); var destination = query.Destination?.Trim().ToUpperInvariant();
            if (origin is null || destination is null || origin == destination) throw new Rule("Pilih stasiun asal dan tujuan yang berbeda.");
            var stations = await db.Stations.Where(x => x.Active && (x.Id == origin || x.Id == destination)).ToListAsync(ct);
            if (stations.Count != 2) throw new Rule("Stasiun tidak ditemukan.");
            if (query.Class is not (null or "" or "economy" or "executive") || query.Sort is not (null or "" or "departure" or "price" or "duration") || query.MaxPrice is < 0) throw new Rule("Filter atau urutan kereta tidak valid.");
            var schedules = await db.Schedules.Where(x => x.Origin == origin && x.Destination == destination).ToListAsync(ct);
            var stock = await db.Inventory.Where(x => x.Product == "train" && x.Date == day).ToDictionaryAsync(x => x.OfferId, ct);
            var items = schedules.Select(s => Train(s, day, stock, stations)).Where(r => r.Departure > DateTimeOffset.UtcNow.AddMinutes(15));
            if (query.Time is not (null or ""))
            {
                if (!int.TryParse(query.Time, out int hour) || hour is not (0 or 6 or 12 or 18)) throw new Rule("Rentang waktu tidak valid.");
                items = items.Where(r => r.Departure.ToOffset(TimeSpan.FromHours(7)).Hour / 6 == hour / 6);
            }
            var filtered = items.Select(r => r with { Options = r.Options.Where(o => (string.IsNullOrEmpty(query.Class) || o.Id == query.Class) && (query.MaxPrice is null || o.Price <= query.MaxPrice) && o.Available >= query.Passengers).ToArray() }).Where(r => r.Options.Length > 0);
            return Ok(query.Sort switch { "price" => filtered.OrderBy(r => r.Options.Min(x => x.Price)), "duration" => filtered.OrderBy(r => r.DurationMinutes), _ => filtered.OrderBy(r => r.Departure) });
        }
        catch (Rule e) { return Problem(e.Message, statusCode: e.Status); }
    }
    public record Fare(string Id, string Name, long Price, int Available);
    public record TrainResult(string Id, string Name, string Number, Station Origin, Station Destination, DateTimeOffset Departure, DateTimeOffset Arrival, int DurationMinutes, Fare[] Options);
    static TrainResult Train(Schedule s, DateOnly day, Dictionary<string, Inventory> stock, List<Station> stations)
    {
        var (a,b) = Catalog.TravelTimes(s, day);
        Fare FareFor(string id, string label, long price)
        {
            var r = stock.GetValueOrDefault(Catalog.TrainKey(s.Id, id));
            return new(id, label, r?.UnitPrice ?? price, r?.Available ?? Catalog.Capacity("train"));
        }
        return new(s.Id, s.Name, s.Number, stations.Single(x => x.Id == s.Origin), stations.Single(x => x.Id == s.Destination), a,b,s.DurationMinutes,[FareFor("economy","Ekonomi",s.Economy),FareFor("executive","Eksekutif",s.Executive)]);
    }
    [HttpGet("trains/{id}/seats")]
    public async Task<IActionResult> Seats(string id,DateOnly? departureDate,[FromQuery(Name="class")] string? fare,[FromServices] RailSeats seats,CancellationToken ct)
    {
        if(!config.GetValue<bool>("Demo:Seed"))return NotFound();
        try
        {
            var selection=new Selection(id,fare,departureDate,1,null,null,null,null,0,0,null);
            var quote=await catalog.Quote("train",selection,ct);
            var key=quote.InventoryKeys.Single();
            var row=await db.Inventory.FindAsync([key],ct);
            return Ok(await seats.List(key,row?.Capacity??Catalog.Capacity("train"),ct));
        }
        catch(Rule e){return Problem(e.Message,statusCode:e.Status);}
    }
    [HttpGet("trains/{id}")]
    public async Task<IActionResult> TrainDetail(string id, DateOnly? departureDate, CancellationToken ct)
    {
        try
        {
            var day = catalog.Date(departureDate); var s = await db.Schedules.FindAsync([id], ct);
            if (s is null) return NotFound();
            var stations = await db.Stations.Where(x => x.Active && (x.Id == s.Origin || x.Id == s.Destination)).ToListAsync(ct);
            if (stations.Count != 2) return NotFound();
            var stock = await db.Inventory.Where(x => x.Product == "train" && x.Date == day && (x.OfferId == s.Id + ":economy" || x.OfferId == s.Id + ":executive")).ToDictionaryAsync(x => x.OfferId, ct);
            return Ok(Train(s, day, stock, stations));
        }
        catch (Rule e) { return Problem(e.Message, statusCode: e.Status); }
    }
    [HttpGet("hotels/search")]
    public async Task<IActionResult> Hotels([FromQuery] HotelQuery query, CancellationToken ct)
    {
        try
        {
            var (a,b) = catalog.Stay(query.CheckIn, query.CheckOut); Catalog.Count(query.Guests, 12, "Jumlah tamu 1 hingga 12."); Catalog.Count(query.Rooms, 4, "Jumlah kamar 1 hingga 4.");
            if (string.IsNullOrWhiteSpace(query.City)) throw new Rule("Pilih kota atau area.");
            if (query.Sort is not (null or "" or "price" or "rating") || query.MinRating is < 0 or > 10 || query.MaxPrice is < 0) throw new Rule("Filter hotel tidak valid.");
            var city = query.City.Trim().ToLowerInvariant(); var roomRows = await db.Rooms.Where(r => r.Active && r.Guests * query.Rooms >= query.Guests).ToListAsync(ct);
            var properties = await db.Hotels.Where(x => x.Active && (x.City.ToLower().Contains(city) || x.Area.ToLower().Contains(city)) && (query.MinRating == null || x.Rating >= query.MinRating)).ToListAsync(ct);
            var stock = await db.Inventory.Where(x => x.Product == "hotel" && x.Date >= a && x.Date < b).ToDictionaryAsync(x => x.Id, ct);
            var ranked = properties.Where(h => string.IsNullOrWhiteSpace(query.Facility) || h.Facilities.Split(',').Any(x => x.Trim().Equals(query.Facility.Trim(), StringComparison.OrdinalIgnoreCase))).Select(h => new { hotel = h, nightlyPrice = roomRows.Where(r => r.HotelId == h.Id).Select(r => RoomPrice(r, a,b,stock)).Where(r => r.Available >= query.Rooms).Select(r => r.NightlyPrice).DefaultIfEmpty(0).Min() }).Where(x => x.nightlyPrice > 0 && (query.MaxPrice is null || x.nightlyPrice <= query.MaxPrice));
            return Ok(query.Sort == "price" ? ranked.OrderBy(x => x.nightlyPrice) : ranked.OrderByDescending(x => x.hotel.Rating));
        }
        catch (Rule e) { return Problem(e.Message, statusCode: e.Status); }
    }
    public record RoomRate(string Id, string Name, string Photo, int Guests, bool Refundable, long NightlyPrice, int Available);
    static RoomRate RoomPrice(Room r, DateOnly a, DateOnly b, Dictionary<string, Inventory> stock)
    {
        var rows = Enumerable.Range(0, b.DayNumber - a.DayNumber).Select(i => stock.GetValueOrDefault(Catalog.Key("hotel", r.Id, a.AddDays(i)))).ToArray();
        var subtotal = rows.Sum(x => x?.UnitPrice ?? r.NightlyRate);
        return new(r.Id, r.Name,r.Photo,r.Guests,r.Refundable,(subtotal + subtotal * 10 / 100) / rows.Length,rows.Min(x => x?.Available ?? Catalog.Capacity("hotel")));
    }
    [HttpGet("hotels/{id}"), HttpGet("hotels/{id}/availability")]
    public async Task<IActionResult> HotelDetail(string id, DateOnly? checkIn, DateOnly? checkOut, CancellationToken ct)
    {
        try
        {
            var start = catalog.Date(checkIn ?? catalog.Today.AddDays(1));
            var (a,b) = catalog.Stay(start, checkOut ?? start.AddDays(2));
            var hotel = await db.Hotels.SingleOrDefaultAsync(x => x.Id == id && x.Active, ct);
            if (hotel is null) return NotFound();
            var rooms = await db.Rooms.Where(r => r.HotelId == id && r.Active).ToListAsync(ct);
            var keys = rooms.Select(x => x.Id).ToArray();
            var stock = await db.Inventory.Where(x => x.Product == "hotel" && keys.Contains(x.OfferId) && x.Date >= a && x.Date < b).ToDictionaryAsync(x => x.Id, ct);
            return Ok(new { hotel, rooms = rooms.Select(x => RoomPrice(x, a,b,stock)), checkIn = a, checkOut = b });
        }
        catch (Rule e) { return Problem(e.Message, statusCode: e.Status); }
    }
    [HttpPost("{product:regex(^(trains|hotels)$)}/recheck")]
    public async Task<IActionResult> Recheck(string product, Selection selection, CancellationToken ct)
    {
        try { var o = await catalog.Quote(product == "trains" ? "train" : "hotel", selection, ct); return o.Available < o.Units ? Problem("Stok tidak lagi tersedia.", statusCode: 409) : Ok(o); }
        catch (Rule e) { return Problem(e.Message, statusCode: e.Status); }
    }
}
