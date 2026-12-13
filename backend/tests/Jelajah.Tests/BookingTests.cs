using Jelajah.Domain;
using Xunit;

namespace Jelajah.Tests;

public class BookingTests
{
    static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-09-12T00:00:00Z");

    [Fact]
    public void Paid_booking_needs_provider_confirmation_before_document()
    {
        var booking = new Booking { ExpiresAt = Now.AddMinutes(15), Total = 500000 };
        Assert.False(booking.DocumentReady);
        Assert.True(booking.MarkPaid(Now, 500000, "IDR"));
        Assert.Equal(BookingStatus.ConfirmationPending, booking.Status);
        Assert.False(booking.DocumentReady);
        Assert.True(booking.ConfirmProvider("RAIL-DEMO-1"));
        Assert.True(booking.DocumentReady);
    }

    [Fact]
    public void Rejects_wrong_amount_currency_and_expired_hold()
    {
        var booking = new Booking { ExpiresAt = Now.AddMinutes(1), Total = 500000 };
        Assert.False(booking.MarkPaid(Now, 1, "IDR"));
        Assert.False(booking.MarkPaid(Now, 500000, "USD"));
        Assert.False(booking.MarkPaid(Now.AddMinutes(1), 500000, "IDR"));
        Assert.True(booking.Expire(Now.AddMinutes(1)));
        Assert.Equal(BookingStatus.Expired, booking.Status);
    }
}
