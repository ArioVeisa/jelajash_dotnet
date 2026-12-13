using Jelajah.Domain;
using Jelajah.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Jelajah.Api;

public static class DemoSeed
{
    public static async Task Run(JelajahDb db, IConfiguration config, IPasswordHasher<Account> hasher)
    {
        if (!await db.Stations.AnyAsync())
        {
            db.Stations.AddRange(new Station { Id="GMR", Name="Gambir", City="Jakarta" }, new Station { Id="YK", Name="Yogyakarta", City="Yogyakarta" }, new Station { Id="BD", Name="Bandung", City="Bandung" }, new Station { Id="SGU", Name="Surabaya Gubeng", City="Surabaya" });
            db.Schedules.AddRange(Train("taksaka", "Taksaka", "KA 68", "GMR","YK",7,0,370,495000,645000), Train("fajar-utama","Fajar Utama YK","KA 88","GMR","YK",6,40,425,370000,515000), Train("argo-lawu","Argo Lawu","KA 8","GMR","YK",20,45,370,525000,690000), Train("taksaka-jakarta","Taksaka","KA 67","YK","GMR",8,0,370,495000,645000), Train("parahyangan","Parahyangan","KA 142","GMR","BD",8,10,175,175000,275000), Train("sancaka","Sancaka","KA 120","YK","SGU",7,20,265,225000,345000));
            db.Hotels.AddRange(Stay("ndalem-sela","Ndalem Sela","Yogyakarta","Malioboro","stay2",8.9m), Stay("taman-ratri","Taman Ratri","Yogyakarta","Prawirotaman","stay1",8.5m), Stay("paviliun-kota","Paviliun Kota","Yogyakarta","Gondomanan","stay5",8.3m), Stay("taman-ubud","Taman Ubud","Bali","Ubud","stay2",8.8m), Stay("paviliun-braga","Paviliun Braga","Bandung","Braga","stay1",8.4m), Stay("ruang-menteng","Ruang Menteng","Jakarta","Menteng","stay5",8.2m));
            db.Rooms.AddRange(RoomFor("sela-deluxe","ndalem-sela","Deluxe Double",618182,true),RoomFor("sela-twin","ndalem-sela","Superior Twin",536364,false),RoomFor("ratri-deluxe","taman-ratri","Deluxe Double",490909,true),RoomFor("paviliun-deluxe","paviliun-kota","Deluxe Double",431818,true),RoomFor("ubud-deluxe","taman-ubud","Deluxe Double",700000,true),RoomFor("braga-deluxe","paviliun-braga","Deluxe Double",560000,true),RoomFor("menteng-deluxe","ruang-menteng","Deluxe Double",650000,true));
            var day=DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime);
            db.Promotions.Add(new Promotion { Id="JELAJAH10", Name="Potongan kereta sandbox", Product="train", Percent=10, Cap=25000, Starts=day, Ends=day.AddDays(365), Active=true });
        }
        if (config["Demo:AdminPassword"] is { Length: >= 10 } password)
        {
            foreach(var (email,name,role) in new[] { ("admin@example.test","Admin Jelajah","SuperAdmin"),("finance@example.test","Finance Jelajah","FinanceAdmin"),("ops@example.test","Operations Jelajah","OperationsAdmin"),("support@example.test","Dukungan Jelajah","CustomerSupport") })
            {
                if (await db.Accounts.AnyAsync(x=>x.Email==email)) continue;
                var u=new Account { Name=name, Email=email, Role=role }; u.PasswordHash=hasher.HashPassword(u,password); db.Accounts.Add(u);
            }
        }
        await db.SaveChangesAsync();
    }
    static Schedule Train(string id,string name,string number,string origin,string destination,int h,int m,int duration,long economy,long executive) => new() { Id=id,Name=name,Number=number,Origin=origin,Destination=destination,Departs=new TimeOnly(h,m),DurationMinutes=duration,Economy=economy,Executive=executive };
    static Hotel Stay(string id,string name,string city,string area,string photo,decimal rating) => new() { Id=id,Name=name,City=city,Area=area,Address=area+", "+city+" · lokasi ilustrasi",Facilities="Wi-Fi,Kolam renang,Parkir",Photo=photo,Rating=rating };
    static Room RoomFor(string id,string hotel,string name,long price,bool refundable) => new() { Id=id,HotelId=hotel,Name=name,Guests=2,NightlyRate=price,Refundable=refundable,Photo=refundable?"stay3":"stay5" };
}
