using VirGo.Application.Marketplace;
using VirGo.Domain.Marketplace;
using VirGo.Infrastructure;

namespace VirGo.UnitTests;

public sealed class BookingStatusRepositoryTests
{
    private const string VenueId = "11111111-1111-4111-8111-111111111111";
    private const string OwnerId = "22222222-2222-4222-8222-222222222222";

    [Fact]
    public async Task ConfirmAndCancelAtomicallyBooksAndReleasesDateWithFullOwnerRefund()
    {
        var dates = new InMemoryVenueAvailabilityRepository();
        var bookings = new InMemoryBookingRepository(dates);
        var booking = NewBooking("2027-08-15");
        await bookings.AddAsync(booking);

        var confirmed = await bookings.UpdateStatusAsync(booking.Id, [VenueId], "confirmed", DateTime.UtcNow);
        Assert.Equal(BookingStatusUpdateResult.Updated, confirmed);
        Assert.Contains(await dates.ListAsync(VenueId, new(2027, 8, 15), new(2027, 8, 15)), item => item.BookingId == booking.Id);

        var cancelled = await bookings.UpdateStatusAsync(booking.Id, [VenueId], "cancelled", DateTime.UtcNow);
        Assert.Equal(BookingStatusUpdateResult.Updated, cancelled);
        var updated = await bookings.FindByIdAsync(booking.Id);
        Assert.Equal("cancelled", updated!.Status);
        Assert.Equal(booking.Deposit, updated.CancellationRefund);
        Assert.DoesNotContain(await dates.ListAsync(VenueId, new(2027, 8, 15), new(2027, 8, 15)), item => item.BookingId == booking.Id);
    }

    [Fact]
    public async Task ConfirmingOccupiedDateLeavesBookingPending()
    {
        var dates = new InMemoryVenueAvailabilityRepository();
        var bookings = new InMemoryBookingRepository(dates);
        var booking = NewBooking("2027-05-20"); // fecha bloqueada en los datos de prueba
        await bookings.AddAsync(booking);

        var result = await bookings.UpdateStatusAsync(booking.Id, [VenueId], "confirmed", DateTime.UtcNow);

        Assert.Equal(BookingStatusUpdateResult.DateUnavailable, result);
        Assert.Equal("pending_payment", (await bookings.FindByIdAsync(booking.Id))!.Status);
    }

    private static Booking NewBooking(string date) => new()
    {
        Id = Guid.NewGuid().ToString("D"), ClientId = Guid.NewGuid().ToString("D"), IdempotencyKey = Guid.NewGuid().ToString("D"),
        ClientName = "Cliente", VenueId = VenueId, VenueName = "Salón", Date = date, Hours = 4,
        Total = 10000m, Deposit = 3000m, Folio = "VG-2027-9999", Status = "pending_payment",
        CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
    };
}
