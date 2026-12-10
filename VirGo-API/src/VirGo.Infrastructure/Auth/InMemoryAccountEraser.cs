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
    InMemoryMfaChallengeRepository mfaChallenges,
    InMemoryNoticeRepository notices,
    InMemoryVenueRepository venues,
    InMemoryVenueAvailabilityRepository dates,
    InMemoryQuoteRepository quotes,
    InMemoryBookingRepository bookings,
    InMemoryEventRepository events,
    InMemoryEventGuestRepository guests,
    InMemoryEventTaskRepository tasks,
    InMemoryProviderRepository providers,
    InMemoryGigRepository gigs,
    InMemoryReviewReader reviews,
    InMemoryFavoriteRepository favorites,
    InMemoryConversationRepository conversations,
    VirGo.Infrastructure.Push.InMemoryDeviceRepository devices,
    VirGo.Infrastructure.Safety.InMemoryReportRepository reports,
    VirGo.Infrastructure.Safety.InMemoryBlockRepository blocks,
    ICacheService cache,
    IClock clock) : IAccountEraser
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public async Task<DeleteAccountResult> EraseAsync(string userId, string today, CancellationToken cancellationToken = default)
    {
        await Gate.WaitAsync(cancellationToken);
        try
        {
            if (await users.FindByIdAsync(userId, cancellationToken) is null) return DeleteAccountResult.NotFound;
            if (bookings.HasActive(userId, venues.OwnedIds(userId), today)) return DeleteAccountResult.ActiveBookings;
            return await EraseUnlockedAsync(userId, cancellationToken) ? DeleteAccountResult.Deleted : DeleteAccountResult.NotFound;
        }
        finally
        {
            Gate.Release();
        }
    }

    private async Task<bool> EraseUnlockedAsync(string userId, CancellationToken cancellationToken)
    {
        var tombstone = Guid.NewGuid().ToString("D");
        var now = clock.UtcNow;
        await sessions.DeleteAllAsync(userId, cancellationToken);

        var venueIds = venues.RemoveOwned(userId);
        dates.RemoveForVenues(venueIds);
        var providerIds = providers.RemoveForUser(userId);
        gigs.RemoveForProviders(providerIds);
        await reviews.RemoveForUserOrTargetsAsync(userId, [.. venueIds, .. providerIds], cancellationToken);
        quotes.EraseClient(userId, tombstone, [.. venueIds, .. providerIds], now);
        bookings.AnonymizeClient(userId, tombstone, now);
        var eventIds = events.RemoveOwned(userId);
        guests.RemoveForEvents(eventIds);
        tasks.RemoveForEvents(eventIds);
        favorites.RemoveForUserOrTargets(userId, [.. venueIds, .. providerIds]);
        conversations.RemoveForParticipant(userId);
        devices.RemoveForUser(userId);
        reports.RemoveForUser(userId);
        blocks.RemoveForUser(userId);
        notices.RemoveForUser(userId);
        resets.RemoveForUser(userId);
        mfaChallenges.RemoveForUser(userId);
        var removed = users.Remove(userId);

        await CachedVenueRepository.InvalidateOwnerAsync(cache, userId, venueIds, cancellationToken);
        return removed;
    }
}
