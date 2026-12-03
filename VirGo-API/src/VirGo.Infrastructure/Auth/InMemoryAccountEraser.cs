using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Infrastructure.Caching;
using VirGo.Infrastructure.Jobs;

namespace VirGo.Infrastructure.Auth;

/// <summary>Borrado definitivo con los repositorios en memoria (desarrollo y pruebas). Mismas reglas que <see cref="MongoAccountEraser"/>.</summary>
public sealed class InMemoryAccountEraser(
    InMemoryUserRepository users,
    ISessionRepository sessions,
    InMemoryPasswordResetRepository resets,
    InMemoryNoticeRepository notices,
    InMemoryVenueRepository venues,
    InMemoryVenueAvailabilityRepository dates,
    InMemoryQuoteRepository quotes,
    InMemoryBookingRepository bookings,
    InMemoryEventRepository events,
    InMemoryEventGuestRepository guests,
    InMemoryEventTaskRepository tasks,
    ICacheService cache,
    IClock clock) : IAccountEraser
{
    public Task<bool> HasActiveBookingsAsync(string userId, string today, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(bookings.HasActive(userId, venues.OwnedIds(userId), today));
    }

    public async Task<bool> EraseAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (await users.FindByIdAsync(userId, cancellationToken) is null) return false;

        var tombstone = Guid.NewGuid().ToString("D");
        var now = clock.UtcNow;
        await sessions.DeleteAllAsync(userId, cancellationToken);

        var venueIds = venues.RemoveOwned(userId);
        dates.RemoveForVenues(venueIds);
        quotes.EraseClient(userId, tombstone, venueIds, now);
        bookings.AnonymizeClient(userId, tombstone, now);
        var eventIds = events.RemoveOwned(userId);
        guests.RemoveForEvents(eventIds);
        tasks.RemoveForEvents(eventIds);
        notices.RemoveForUser(userId);
        resets.RemoveForUser(userId);
        var removed = users.Remove(userId);

        await CachedVenueRepository.InvalidateOwnerAsync(cache, userId, venueIds, cancellationToken);
        return removed;
    }
}
