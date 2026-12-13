namespace Jelajah.Domain;

public enum BookingStatus { PendingPayment, ConfirmationPending, Issued, CancelRequested, Cancelled, Refunded, Expired, Failed }
public enum PaymentStatus { Pending, Succeeded, Failed, Expired, Refunded, PartiallyRefunded }
public enum RefundStatus { Requested, Rejected, Completed }

public sealed class Booking
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = "";
    public string UserId { get; set; } = "";
    public string IdempotencyKey { get; set; } = "";
    public string RequestHash { get; set; } = "";
    public string Product { get; set; } = "";
    public string OfferId { get; set; } = "";
    public string InventoryKeys { get; set; } = "";
    public DateOnly? TravelDate { get; set; }
    public DateOnly? TravelEnd { get; set; }
    public string? HotelId { get; set; }
    public string Title { get; set; } = "";
    public string Option { get; set; } = "";
    public string Description { get; set; } = "";
    public string Policy { get; set; } = "";
    public string ContactEmail { get; set; } = "";
    public string ContactPhone { get; set; } = "";
    public string TravelerName { get; set; } = "";
    public string ProtectedTravelers { get; set; } = "";
    public int Units { get; set; }
    public long Subtotal { get; set; }
    public long Tax { get; set; }
    public long Fee { get; set; }
    public long Discount { get; set; }
    public long Total { get; set; }
    public BookingStatus Status { get; private set; } = BookingStatus.PendingPayment;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? PaidAt { get; private set; }
    public DateTimeOffset? IssuedAt { get; private set; }
    public DateTimeOffset? CancelUntil { get; set; }
    public string? ProviderReference { get; private set; }
    public string? CancelReason { get; private set; }
    public bool DocumentReady => Status == BookingStatus.Issued && ProviderReference is not null;

    public bool MarkPaid(DateTimeOffset now, long amount, string currency)
    {
        if (Status != BookingStatus.PendingPayment || now >= ExpiresAt || amount != Total || currency != "IDR") return false;
        PaidAt = now;
        Status = BookingStatus.ConfirmationPending;
        return true;
    }

    public bool ConfirmProvider(string reference, DateTimeOffset? now = null)
    {
        if (Status != BookingStatus.ConfirmationPending || string.IsNullOrWhiteSpace(reference)) return false;
        ProviderReference = reference;
        IssuedAt = now ?? DateTimeOffset.UtcNow;
        Status = BookingStatus.Issued;
        return true;
    }

    public bool Expire(DateTimeOffset now)
    {
        if (Status != BookingStatus.PendingPayment || now < ExpiresAt) return false;
        Status = BookingStatus.Expired;
        return true;
    }

    public bool RequestCancellation(DateTimeOffset now, string reason)
    {
        if (Status != BookingStatus.Issued || CancelUntil is null || now >= CancelUntil) return false;
        CancelReason = reason;
        Status = BookingStatus.CancelRequested;
        return true;
    }
    public void ReviewCancellation(bool approved) => Status = Status == BookingStatus.CancelRequested
        ? (approved ? BookingStatus.Refunded : BookingStatus.Issued) : throw new InvalidOperationException();
}

public sealed class Payment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BookingId { get; set; }
    public string IdempotencyKey { get; set; } = "";
    public long Amount { get; set; }
    public string Currency { get; set; } = "IDR";
    public string Provider { get; set; } = "sandbox";
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public string? GatewayReference { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
}

public sealed class Refund
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BookingId { get; set; }
    public Guid PaymentId { get; set; }
    public long Amount { get; set; }
    public string Reason { get; set; } = "";
    public string? ReviewReason { get; set; }
    public RefundStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class Station
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string City { get; set; } = "";
    public bool Active { get; set; } = true;
}

public sealed class Schedule
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Number { get; set; } = "";
    public string Origin { get; set; } = "";
    public string Destination { get; set; } = "";
    public TimeOnly Departs { get; set; }
    public int DurationMinutes { get; set; }
    public long Economy { get; set; }
    public long Executive { get; set; }
}

public sealed class Hotel
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string City { get; set; } = "";
    public string Area { get; set; } = "";
    public string Address { get; set; } = "";
    public string Facilities { get; set; } = "";
    public string Photo { get; set; } = "";
    public decimal Rating { get; set; }
    public bool Active { get; set; } = true;
}

public sealed class Room
{
    public string Id { get; set; } = "";
    public string HotelId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Photo { get; set; } = "";
    public int Guests { get; set; }
    public long NightlyRate { get; set; }
    public bool Refundable { get; set; } = true;
    public bool Active { get; set; } = true;
}

public sealed class Inventory
{
    public string Id { get; set; } = "";
    public string Product { get; set; } = "";
    public string OfferId { get; set; } = "";
    public DateOnly Date { get; set; }
    public int Capacity { get; set; }
    public int Used { get; set; }
    public long UnitPrice { get; set; }
    public int Available => Capacity - Used;
}

public sealed class Promotion
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Product { get; set; } = "";
    public int Percent { get; set; }
    public long Cap { get; set; }
    public DateOnly Starts { get; set; }
    public DateOnly Ends { get; set; }
    public bool Active { get; set; }
}
public sealed class Audit
{
    public long Id { get; set; }
    public string Actor { get; set; } = "";
    public string Action { get; set; } = "";
    public string Entity { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
public sealed class TrainSeat
{
    public string Id { get; set; } = "";
    public string InventoryKey { get; set; } = "";
    public string Label { get; set; } = "";
    public Guid BookingId { get; set; }
}
public sealed class HotelReview
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BookingId { get; set; }
    public string HotelId { get; set; } = "";
    public int Rating { get; set; }
    public string Comment { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
public sealed class SupportSettings
{
    public string Id { get; set; } = "support";
    public string SupportEmail { get; set; } = "";
    public string SupportMessage { get; set; } = "Siapkan kode pesanan saat menghubungi dukungan.";
}
public sealed class Notification
{
    public string Id { get; set; } = "";
    public string Recipient { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Body { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
    public int Attempts { get; set; }
}
public sealed class GatewayEvent
{
    public string Id { get; set; } = "";
    public string Hash { get; set; } = "";
    public DateTimeOffset ReceivedAt { get; set; }
}
