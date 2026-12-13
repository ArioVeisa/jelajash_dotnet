using Jelajah.Domain;
using Jelajah.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Jelajah.Api;

public sealed class RailSeats(JelajahDb db)
{
    public record Seat(string Label,bool Available);
    static string[] Labels(int capacity) => Enumerable.Range(0,capacity).Select(i=>$"{i/4+1}{(char)('A'+i%4)}").ToArray();
    public async Task<Seat[]> List(string key,int capacity,CancellationToken ct)
    {
        var booked=(await db.TrainSeats.Where(x=>x.InventoryKey==key).Select(x=>x.Label).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);
        return Labels(capacity).Select(x=>new Seat(x,!booked.Contains(x))).ToArray();
    }
    public async Task Allocate(Booking b,Inventory row,string[]? selected,CancellationToken ct)
    {
        var available=(await List(row.Id,row.Capacity,ct)).Where(s=>s.Available).Select(s=>s.Label).ToHashSet(StringComparer.Ordinal);
        if(selected is {Length:>0}&&(selected.Length!=b.Units||selected.Any(s=>s is null)||selected.Distinct(StringComparer.Ordinal).Count()!=b.Units))
            throw new Rule("Pilih satu kursi berbeda untuk setiap penumpang.");
        var labels=selected is {Length:>0}?selected:Labels(row.Capacity).Where(available.Contains).Take(b.Units).ToArray();
        if(labels.Length!=b.Units||labels.Any(x=>!available.Contains(x)))throw new Rule("Kursi yang dipilih sudah tidak tersedia.",409);
        db.TrainSeats.AddRange(labels.Select(label=>new TrainSeat { Id=$"{row.Id}:{label}",InventoryKey=row.Id,Label=label,BookingId=b.Id }));
    }
    public Task<string[]> ForBooking(Guid id,CancellationToken ct) => db.TrainSeats.AsNoTracking().Where(s=>s.BookingId==id).OrderBy(s=>s.Label).Select(s=>s.Label).ToArrayAsync(ct);
    public Task Release(Guid id,CancellationToken ct) => db.TrainSeats.Where(x=>x.BookingId==id).ExecuteDeleteAsync(ct);
}
