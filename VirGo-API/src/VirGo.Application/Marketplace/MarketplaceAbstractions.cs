using VirGo.Application.Common;
using VirGo.Domain.Marketplace;

namespace VirGo.Application.Marketplace;

/// <summary>Búsqueda por cercanía (spec 111): punto del usuario y radio en kilómetros.</summary>
public sealed record GeoQuery(double Latitude, double Longitude, double RadiusKm)
{
    public const double DefaultRadiusKm = 10;
    public const double MinRadiusKm = 0.5;
    public const double MaxRadiusKm = 50;
    private const double EarthRadiusKm = 6371.0088;

    /// <summary>Distancia de Haversine en kilómetros entre el punto consultado y otro <c>[lng, lat]</c>.</summary>
    public double DistanceKmTo(double[] coordinates)
    {
        static double Radians(double degrees) => degrees * Math.PI / 180;
        var deltaLatitude = Radians(coordinates[1] - Latitude);
        var deltaLongitude = Radians(coordinates[0] - Longitude);
        var a = Math.Pow(Math.Sin(deltaLatitude / 2), 2)
            + Math.Cos(Radians(Latitude)) * Math.Cos(Radians(coordinates[1])) * Math.Pow(Math.Sin(deltaLongitude / 2), 2);
        return 2 * EarthRadiusKm * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }
}

public sealed class DuplicateBookingIdempotencyException : Exception
{
    public DuplicateBookingIdempotencyException() : base("The booking idempotency key already exists.")
    {
    }
}

public interface IVenueRepository
{
    Task<IReadOnlyList<Venue>> ListPublishedAsync(string? zone, string? category, PageRequest? page = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<NearbyVenue>> ListNearbyAsync(GeoQuery near, string? zone, string? category, PageRequest? page = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Venue>> ListOwnedAsync(string ownerId, CancellationToken cancellationToken = default);
    Task<Venue?> FindPublishedAsync(string id, CancellationToken cancellationToken = default);
    Task<Venue> CreateAsync(CreateVenueCommand command, CancellationToken cancellationToken = default);
    Task<Venue?> UpdateAsync(PatchVenueCommand command, CancellationToken cancellationToken = default);
    Task<Venue?> PublishAsync(string venueId, string ownerId, CancellationToken cancellationToken = default);
    Task<VenueDeletionResult> DeleteAsync(string venueId, string ownerId, string todayMexico, DateTime now, CancellationToken cancellationToken = default) =>
        Task.FromResult(VenueDeletionResult.NotFound);
    Task<VenueUnpublishResult> UnpublishAsync(string venueId, string ownerId, DateTime now, CancellationToken cancellationToken = default) =>
        Task.FromResult(VenueUnpublishResult.NotFound);
}

public enum VenueDeletionResult { Deleted, ActiveBookings, NotFound }
public enum VenueUnpublishResult { Unpublished, NotFound, NotPublished }

public interface IFavoriteRepository
{
    Task<IReadOnlyList<Favorite>> ListAsync(string userId, PageRequest page, CancellationToken cancellationToken = default);
    Task<Favorite?> AddAsync(Favorite favorite, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(string userId, string targetType, string targetId, CancellationToken cancellationToken = default);
}

/// <summary>Read-only lookup needed to snapshot a published provider when a client favorites it.</summary>
public interface IFavoriteProviderLookup
{
    Task<FavoriteTarget?> FindPublishedAsync(string providerId, CancellationToken cancellationToken = default);
}

public interface IQuoteRepository
{
    Task AddAsync(Quote quote, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Quote>> ListVisibleAsync(string clientId, IReadOnlyCollection<string> targetIds, PageRequest? page = null, CancellationToken cancellationToken = default);
    Task<Quote?> FindVisibleAsync(string id, string clientId, IReadOnlyCollection<string> targetIds, CancellationToken cancellationToken = default);
    Task<Quote?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<Quote?> UpdateAsync(Quote quote, string expectedStatus, CancellationToken cancellationToken = default);
    Task<Quote?> AcceptAsync(Quote quote, string expectedStatus, string idempotencyKey, CancellationToken cancellationToken = default);
}

public interface IBookingRepository
{
    Task<IReadOnlyList<Booking>> ListVisibleAsync(string userId, IReadOnlyCollection<string> venueIds, PageRequest? page = null, CancellationToken cancellationToken = default);
    Task<Booking?> FindVisibleAsync(string id, string userId, IReadOnlyCollection<string> venueIds, CancellationToken cancellationToken = default);
    Task<Booking?> FindByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<Booking?> FindByFolioVisibleAsync(string folio, string userId, IReadOnlyCollection<string> venueIds, CancellationToken cancellationToken = default);
    Task<Booking?> FindByIdempotencyKeyAsync(string clientId, string idempotencyKey, CancellationToken cancellationToken = default);
    Task<string> NextFolioAsync(int year, CancellationToken cancellationToken = default);
    Task AddAsync(Booking booking, CancellationToken cancellationToken = default);
    Task<BookingStatusUpdateResult> UpdateStatusAsync(string id, IReadOnlyCollection<string> ownedVenueIds, string status, DateTime now, CancellationToken cancellationToken = default) =>
        Task.FromResult(BookingStatusUpdateResult.InvalidTransition);
}

public enum BookingStatusUpdateResult { Updated, NotFound, Forbidden, InvalidTransition, DateUnavailable, DateMismatch }
