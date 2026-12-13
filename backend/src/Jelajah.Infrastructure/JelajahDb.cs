using Jelajah.Domain;
using Microsoft.EntityFrameworkCore;

namespace Jelajah.Infrastructure;

public sealed class Account
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Email { get; set; } = "";
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = "Customer";
    public DateTimeOffset? EmailVerifiedAt { get; set; }
}
public sealed class Session
{
    public string Id { get; set; } = "";
    public string UserId { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public bool IsReset { get; set; }
    public bool IsVerification { get; set; }
}
public sealed class JelajahDb(DbContextOptions<JelajahDb> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Refund> Refunds => Set<Refund>();
    public DbSet<Station> Stations => Set<Station>();
    public DbSet<Schedule> Schedules => Set<Schedule>();
    public DbSet<Hotel> Hotels => Set<Hotel>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Inventory> Inventory => Set<Inventory>();
    public DbSet<Promotion> Promotions => Set<Promotion>();
    public DbSet<Audit> Audits => Set<Audit>();
    public DbSet<GatewayEvent> Events => Set<GatewayEvent>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<TrainSeat> TrainSeats => Set<TrainSeat>();
    public DbSet<HotelReview> HotelReviews => Set<HotelReview>();
    public DbSet<SupportSettings> SupportSettings => Set<SupportSettings>();

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<Account>().HasIndex(x => x.Email).IsUnique();
        m.Entity<Session>().HasIndex(x => x.UserId);
        m.Entity<Session>().HasOne<Account>().WithMany().HasForeignKey(x => x.UserId);
        m.Entity<Booking>().HasOne<Account>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Booking>().HasIndex(x => x.Code).IsUnique();
        m.Entity<TrainSeat>().HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId);
        m.Entity<TrainSeat>().HasIndex(x=>x.InventoryKey);
        m.Entity<HotelReview>().HasOne<Booking>().WithOne().HasForeignKey<HotelReview>(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<HotelReview>().HasOne<Hotel>().WithMany().HasForeignKey(x => x.HotelId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<HotelReview>().HasIndex(x => new { x.HotelId, x.CreatedAt });
        m.Entity<Booking>().HasIndex(x => new { x.UserId, x.IdempotencyKey }).IsUnique();
        m.Entity<Booking>().HasIndex(x => new { x.Status, x.ExpiresAt });
        m.Entity<Notification>().HasIndex(x => new { x.DeliveredAt, x.NextAttemptAt });
        m.Entity<Booking>().Property(x => x.Status).HasConversion<string>();
        m.Entity<Payment>().HasOne<Booking>().WithMany().HasForeignKey(x => x.BookingId);
        m.Entity<Payment>().HasIndex(x => x.BookingId).IsUnique();
        m.Entity<Payment>().Property(x => x.Status).HasConversion<string>();
        m.Entity<Refund>().HasOne<Payment>().WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Refund>().HasIndex(x => x.BookingId).IsUnique();
        m.Entity<Refund>().Property(x => x.Status).HasConversion<string>();
        m.Entity<Room>().HasOne<Hotel>().WithMany().HasForeignKey(x => x.HotelId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Inventory>().HasIndex(x => new { x.Product, x.OfferId, x.Date }).IsUnique();
        m.Entity<Inventory>().ToTable(t => t.HasCheckConstraint("CK_Inventory_Stock", "\"Used\" >= 0 AND \"Capacity\" >= \"Used\" AND \"UnitPrice\" >= 0"));
    }
}
