using System.Globalization;
using MongoDB.Bson;
using MongoDB.Driver;
using VirGo.Application.Common;
using VirGo.Application.Jobs;
using VirGo.Application.Marketplace;
using VirGo.Domain.Marketplace;
using VirGo.Infrastructure.Caching;

namespace VirGo.Infrastructure;

public sealed class InMemoryVenueRepository : IVenueRepository
{
    public const string DemoVenueId = "11111111-1111-4111-8111-111111111111";

    private readonly List<Venue> venues =
    [
        new Venue
        {
            Id = DemoVenueId,
            OwnerId = "22222222-2222-4222-8222-222222222222",
            Name = "VirGo Demo Venue",
            ShortName = "Demo Venue",
            Description = "Venue de demostración para el flujo inicial de VirGo.",
            Address = "Centro, Querétaro",
            Zone = "Centro",
            Capacity = 150,
            BasePrice = 45000m,
            PriceUnit = "day",
            MinimumHours = 1,
            Categories = ["Salon"],
            Amenities = ["Estacionamiento"],
            Photos = [],
            Status = "published",
            RatingAverage = 5m,
            RatingCount = 1,
            Coordinates = [-100.3899, 20.5888]
        }
    ];

    private readonly InMemoryBookingRepository bookings;
    private readonly InMemoryQuoteRepository quotes;
    private readonly InMemoryVenueAvailabilityRepository availability;
    private readonly InMemoryFavoriteRepository favorites;

    public InMemoryVenueRepository(
        InMemoryBookingRepository bookings,
        InMemoryQuoteRepository quotes,
        InMemoryVenueAvailabilityRepository availability,
        InMemoryFavoriteRepository favorites)
    {
        this.bookings = bookings;
        this.quotes = quotes;
        this.availability = availability;
        this.favorites = favorites;
    }

    internal string[] OwnedIds(string ownerId)
    {
        lock (venues) return venues.Where(venue => venue.OwnerId == ownerId).Select(venue => venue.Id).ToArray();
    }

    internal string[] RemoveOwned(string ownerId)
    {
        lock (venues)
        {
            var ids = venues.Where(venue => venue.OwnerId == ownerId).Select(venue => venue.Id).ToArray();
            venues.RemoveAll(venue => venue.OwnerId == ownerId);
            return ids;
        }
    }

    public Task<IReadOnlyList<Venue>> ListPublishedAsync(string? zone, string? category, PageRequest? page = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        page ??= PageRequest.First;
        var result = venues.Where(venue =>
            (string.IsNullOrWhiteSpace(zone) || string.Equals(zone, venue.Zone, StringComparison.OrdinalIgnoreCase))
            && (string.IsNullOrWhiteSpace(category) || venue.Categories.Contains(category, StringComparer.OrdinalIgnoreCase))
            && venue.Status == "published")
            .OrderBy(venue => venue.Id, StringComparer.Ordinal)
            .Skip(page.Skip)
            .Take(page.Fetch)
            .ToArray();
        return Task.FromResult<IReadOnlyList<Venue>>(result);
    }

    public Task<IReadOnlyList<NearbyVenue>> ListNearbyAsync(GeoQuery near, string? zone, string? category, PageRequest? page = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        page ??= PageRequest.First;
        var result = venues
            .Where(venue => venue.Status == "published" && venue.Coordinates is { Length: 2 }
                && (string.IsNullOrWhiteSpace(zone) || string.Equals(zone, venue.Zone, StringComparison.OrdinalIgnoreCase))
                && (string.IsNullOrWhiteSpace(category) || venue.Categories.Contains(category, StringComparer.OrdinalIgnoreCase)))
            .Select(venue => new NearbyVenue(venue, near.DistanceKmTo(venue.Coordinates!)))
            .Where(nearby => nearby.DistanceKm <= near.RadiusKm)
            .OrderBy(nearby => nearby.DistanceKm)
            .ThenBy(nearby => nearby.Venue.Id, StringComparer.Ordinal)
            .Skip(page.Skip)
            .Take(page.Fetch)
            .ToArray();
        return Task.FromResult<IReadOnlyList<NearbyVenue>>(result);
    }

    public Task<Venue?> FindPublishedAsync(string id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<Venue?>(venues.FirstOrDefault(venue => venue.Id == id && venue.Status == "published"));
    }

    public Task<IReadOnlyList<Venue>> ListOwnedAsync(string ownerId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<Venue>>(venues.Where(venue => venue.OwnerId == ownerId && venue.Status != "deleted").ToArray());
    }

    internal Venue? AddReviewRating(string venueId, int stars)
    {
        lock (venues)
        {
            var index = venues.FindIndex(venue => venue.Id == venueId);
            if (index < 0) return null;
            var current = venues[index];
            var count = current.RatingCount + 1;
            var updated = new Venue
            {
                Id = current.Id,
                OwnerId = current.OwnerId,
                Name = current.Name,
                ShortName = current.ShortName,
                Description = current.Description,
                Address = current.Address,
                Zone = current.Zone,
                Capacity = current.Capacity,
                BasePrice = current.BasePrice,
                PriceUnit = current.PriceUnit,
                MinimumHours = current.MinimumHours,
                Categories = current.Categories,
                Amenities = current.Amenities,
                Photos = current.Photos,
                Status = current.Status,
                DeletedAt = current.DeletedAt,
                PublishedAt = current.PublishedAt,
                RatingAverage = ((current.RatingAverage * current.RatingCount) + stars) / count,
                RatingCount = count,
                Coordinates = current.Coordinates
            };
            venues[index] = updated;
            return updated;
        }
    }

    internal Venue? SetReviewRating(string venueId, decimal average, int count)
    {
        lock (venues)
        {
            var index = venues.FindIndex(venue => venue.Id == venueId);
            if (index < 0) return null;
            var current = venues[index];
            var updated = new Venue
            {
                Id = current.Id,
                OwnerId = current.OwnerId,
                Name = current.Name,
                ShortName = current.ShortName,
                Description = current.Description,
                Address = current.Address,
                Zone = current.Zone,
                Capacity = current.Capacity,
                BasePrice = current.BasePrice,
                PriceUnit = current.PriceUnit,
                MinimumHours = current.MinimumHours,
                Categories = current.Categories,
                Amenities = current.Amenities,
                Photos = current.Photos,
                Status = current.Status,
                DeletedAt = current.DeletedAt,
                PublishedAt = current.PublishedAt,
                RatingAverage = average,
                RatingCount = count,
                Coordinates = current.Coordinates
            };
            venues[index] = updated;
            return updated;
        }
    }

    public Task<Venue> CreateAsync(CreateVenueCommand command, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var venue = ToVenue(command, Guid.NewGuid().ToString("D"));
        venues.Add(venue);
        return Task.FromResult(venue);
    }

    public Task<Venue?> UpdateAsync(PatchVenueCommand command, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var index = venues.FindIndex(venue => venue.Id == command.VenueId && venue.OwnerId == command.OwnerId && venue.Status != "deleted");
        if (index < 0) return Task.FromResult<Venue?>(null);

        var current = venues[index];
        var updated = new Venue
        {
            Id = current.Id,
            OwnerId = current.OwnerId,
            Name = command.Name ?? current.Name,
            ShortName = command.ShortName ?? current.ShortName,
            Description = command.Description ?? current.Description,
            Address = command.Address ?? current.Address,
            Zone = command.Zone ?? current.Zone,
            Capacity = command.Capacity ?? current.Capacity,
            BasePrice = command.BasePrice ?? current.BasePrice,
            PriceUnit = command.PriceUnit ?? current.PriceUnit,
            MinimumHours = command.MinimumHours ?? current.MinimumHours,
            Categories = command.Categories ?? current.Categories,
            Amenities = command.Amenities ?? current.Amenities,
            Photos = command.Photos?.Select(photo => photo.Url).ToArray() ?? current.Photos,
            Status = current.Status,
            DeletedAt = current.DeletedAt,
            PublishedAt = current.PublishedAt,
            RatingAverage = current.RatingAverage,
            RatingCount = current.RatingCount,
            Coordinates = command.Coordinates ?? current.Coordinates
        };
        venues[index] = updated;
        return Task.FromResult<Venue?>(updated);
    }

    public Task<Venue?> PublishAsync(string venueId, string ownerId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var index = venues.FindIndex(venue => venue.Id == venueId && venue.OwnerId == ownerId && venue.Status != "deleted");
        if (index < 0) return Task.FromResult<Venue?>(null);

        var current = venues[index];
        var published = new Venue
        {
            Id = current.Id,
            OwnerId = current.OwnerId,
            Name = current.Name,
            ShortName = current.ShortName,
            Description = current.Description,
            Address = current.Address,
            Zone = current.Zone,
            Capacity = current.Capacity,
            BasePrice = current.BasePrice,
            PriceUnit = current.PriceUnit,
            MinimumHours = current.MinimumHours,
            Categories = current.Categories,
            Amenities = current.Amenities,
            Photos = current.Photos,
            Status = "published",
            DeletedAt = current.DeletedAt,
            PublishedAt = DateTime.UtcNow,
            RatingAverage = current.RatingAverage,
            RatingCount = current.RatingCount,
            Coordinates = current.Coordinates
        };
        venues[index] = published;
        return Task.FromResult<Venue?>(published);
    }

    public Task<VenueDeletionResult> DeleteAsync(string venueId, string ownerId, string todayMexico, DateTime now, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (venues)
        {
            var index = venues.FindIndex(venue => venue.Id == venueId && venue.OwnerId == ownerId && venue.Status != "deleted");
            if (index < 0) return Task.FromResult(VenueDeletionResult.NotFound);
            if (bookings.HasActiveForVenue(venueId, todayMexico)) return Task.FromResult(VenueDeletionResult.ActiveBookings);
            var current = venues[index];
            venues[index] = CopyVenue(current, "deleted", now);
            quotes.ExpireOpenForVenue(venueId, now);
            if (DateOnly.TryParseExact(todayMexico, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var today))
                availability.RemoveFutureBlocks(venueId, today);
            favorites.RemoveVenue(venueId);
            return Task.FromResult(VenueDeletionResult.Deleted);
        }
    }

    public Task<VenueUnpublishResult> UnpublishAsync(string venueId, string ownerId, DateTime now, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (venues)
        {
            var index = venues.FindIndex(venue => venue.Id == venueId && venue.OwnerId == ownerId && venue.Status != "deleted");
            if (index < 0) return Task.FromResult(VenueUnpublishResult.NotFound);
            if (venues[index].Status != "published") return Task.FromResult(VenueUnpublishResult.NotPublished);
            venues[index] = CopyVenue(venues[index], "draft", now, fillMissingPublishedAt: true);
            return Task.FromResult(VenueUnpublishResult.Unpublished);
        }
    }

    private static Venue CopyVenue(Venue current, string status, DateTime now, bool fillMissingPublishedAt = false) => new()
    {
        Id = current.Id, OwnerId = current.OwnerId, Name = current.Name, ShortName = current.ShortName,
        Description = current.Description, Address = current.Address, Zone = current.Zone, Capacity = current.Capacity,
        BasePrice = current.BasePrice, PriceUnit = current.PriceUnit, MinimumHours = current.MinimumHours,
        Categories = current.Categories, Amenities = current.Amenities, Photos = current.Photos, Status = status,
        RatingAverage = current.RatingAverage, RatingCount = current.RatingCount, Coordinates = current.Coordinates,
        DeletedAt = status == "deleted" ? now : null,
        PublishedAt = fillMissingPublishedAt && current.PublishedAt is null ? now : current.PublishedAt
    };

    private static Venue ToVenue(CreateVenueCommand command, string id) => new()
    {
        Id = id,
        OwnerId = command.OwnerId,
        Name = command.Name,
        ShortName = command.ShortName,
        Description = command.Description,
        Address = command.Address,
        Zone = command.Zone,
        Capacity = command.Capacity,
        BasePrice = command.BasePrice,
        PriceUnit = command.PriceUnit,
        MinimumHours = command.MinimumHours,
        Categories = command.Categories,
        Amenities = command.Amenities,
        Photos = command.Photos.Select(photo => photo.Url).ToArray(),
        Status = "draft",
        RatingAverage = 0m,
        RatingCount = 0,
        Coordinates = command.Coordinates
    };
}

public sealed class InMemoryQuoteRepository : IQuoteRepository, IQuoteExpiry
{
    private readonly List<Quote> quotes = [];
    private readonly Lock gate = new();

    internal void ExpireOpenForVenue(string venueId, DateTime now)
    {
        lock (gate)
        {
            for (var index = 0; index < quotes.Count; index++)
            {
                var quote = quotes[index];
                if (quote.TargetType != "venue" || quote.TargetId != venueId || quote.Status is not ("sent" or "answered")) continue;
                quotes[index] = new Quote
                {
                    Id = quote.Id, ClientId = quote.ClientId, ClientName = quote.ClientName,
                    TargetType = quote.TargetType, TargetId = quote.TargetId, TargetName = quote.TargetName,
                    EventId = quote.EventId, EventType = quote.EventType, EventDate = quote.EventDate,
                    Guests = quote.Guests, RequestedServices = quote.RequestedServices, Message = quote.Message,
                    Response = quote.Response, Status = "expired", AcceptanceIdempotencyKey = quote.AcceptanceIdempotencyKey,
                    CreatedAt = quote.CreatedAt, UpdatedAt = now
                };
            }
        }
    }

    // Las cotizaciones del cliente se conservan para el dueño, sin datos personales; las abiertas vencen.
    internal void EraseClient(string clientId, string tombstone, IReadOnlyCollection<string> targetIds, DateTime now)
    {
        lock (gate)
        {
            for (var index = 0; index < quotes.Count; index++)
            {
                var quote = quotes[index];
                var mine = quote.ClientId == clientId;
                var open = quote.Status is "sent" or "answered";
                if (!mine && !(open && targetIds.Contains(quote.TargetId, StringComparer.Ordinal))) continue;
                quotes[index] = new Quote
                {
                    Id = quote.Id,
                    ClientId = mine ? tombstone : quote.ClientId,
                    ClientName = mine ? VirGo.Application.Auth.DeletedAccount.DisplayName : quote.ClientName,
                    TargetType = quote.TargetType,
                    TargetId = quote.TargetId,
                    TargetName = quote.TargetName,
                    EventId = quote.EventId,
                    EventType = quote.EventType,
                    EventDate = quote.EventDate,
                    Guests = quote.Guests,
                    RequestedServices = quote.RequestedServices,
                    Message = mine ? null : quote.Message,
                    Response = quote.Response,
                    Status = open ? "expired" : quote.Status,
                    CreatedAt = quote.CreatedAt,
                    UpdatedAt = now
                };
            }
        }
    }

    public Task AddAsync(Quote quote, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            quotes.Add(quote);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Quote>> ListVisibleAsync(string clientId, IReadOnlyCollection<string> targetIds, PageRequest? page = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        page ??= PageRequest.First;
        lock (gate)
        {
            var visible = quotes.Where(quote => quote.ClientId == clientId || targetIds.Contains(quote.TargetId, StringComparer.Ordinal))
                .OrderByDescending(quote => quote.CreatedAt).ThenBy(quote => quote.Id, StringComparer.Ordinal)
                .Skip(page.Skip).Take(page.Fetch).ToArray();
            return Task.FromResult<IReadOnlyList<Quote>>(visible);
        }
    }

    public Task<Quote?> FindVisibleAsync(string id, string clientId, IReadOnlyCollection<string> targetIds, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate) return Task.FromResult(quotes.FirstOrDefault(quote => quote.Id == id && (quote.ClientId == clientId || targetIds.Contains(quote.TargetId, StringComparer.Ordinal))));
    }

    public Task<Quote?> FindByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate) return Task.FromResult(quotes.FirstOrDefault(quote => quote.Id == id));
    }

    public Task<Quote?> UpdateAsync(Quote quote, string expectedStatus, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            var index = quotes.FindIndex(item => item.Id == quote.Id && item.Status == expectedStatus);
            if (index < 0) return Task.FromResult<Quote?>(null);
            quotes[index] = quote;
            return Task.FromResult<Quote?>(quote);
        }
    }

    public Task<Quote?> AcceptAsync(Quote quote, string expectedStatus, string idempotencyKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            var index = quotes.FindIndex(item => item.Id == quote.Id && item.Status == expectedStatus);
            if (index < 0) return Task.FromResult<Quote?>(null);
            var accepted = CopyWithAcceptanceKey(quote, idempotencyKey);
            quotes[index] = accepted;
            return Task.FromResult<Quote?>(accepted);
        }
    }

    private static Quote CopyWithAcceptanceKey(Quote quote, string key) => new()
    {
        Id = quote.Id,
        ClientId = quote.ClientId,
        ClientName = quote.ClientName,
        TargetType = quote.TargetType,
        TargetId = quote.TargetId,
        TargetName = quote.TargetName,
        EventId = quote.EventId,
        EventType = quote.EventType,
        EventDate = quote.EventDate,
        Guests = quote.Guests,
        RequestedServices = quote.RequestedServices,
        Message = quote.Message,
        Response = quote.Response,
        Status = quote.Status,
        AcceptanceIdempotencyKey = key,
        CreatedAt = quote.CreatedAt,
        UpdatedAt = quote.UpdatedAt
    };

    public IReadOnlyList<Quote> Snapshot()
    {
        lock (gate)
        {
            return quotes.ToArray();
        }
    }

    public Task<long> ExpireBeforeAsync(DateOnly today, DateTime now, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var cutoff = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        long expired = 0;
        lock (gate)
        {
            for (var index = 0; index < quotes.Count; index++)
            {
                var quote = quotes[index];
                if ((quote.Status is "sent" or "answered")
                    && (string.CompareOrdinal(quote.EventDate, cutoff) < 0
                        || quote.Status == "answered" && (quote.Response?.ValidUntil ?? quote.UpdatedAt.AddDays(15)) <= now))
                {
                    quotes[index] = new Quote
                    {
                        Id = quote.Id,
                        ClientId = quote.ClientId,
                        ClientName = quote.ClientName,
                        TargetType = quote.TargetType,
                        TargetId = quote.TargetId,
                        TargetName = quote.TargetName,
                        EventId = quote.EventId,
                        EventType = quote.EventType,
                        EventDate = quote.EventDate,
                        Guests = quote.Guests,
                        RequestedServices = quote.RequestedServices,
                        Message = quote.Message,
                        Response = quote.Response,
                        Status = "expired",
                        AcceptanceIdempotencyKey = quote.AcceptanceIdempotencyKey,
                        CreatedAt = quote.CreatedAt,
                        UpdatedAt = now
                    };
                    expired++;
                }
            }
        }

        return Task.FromResult(expired);
    }
}

public sealed class InMemoryBookingRepository : IBookingRepository
{
    private readonly InMemoryVenueAvailabilityRepository availability;
    private readonly List<Booking> bookings = [];
    private readonly Dictionary<int, int> folios = [];
    private readonly Dictionary<string, Booking> idempotentBookings = new(StringComparer.Ordinal);
    private readonly Lock gate = new();

    public InMemoryBookingRepository(InMemoryVenueAvailabilityRepository availability) => this.availability = availability;

    internal bool HasActive(string clientId, IReadOnlyCollection<string> venueIds, string today)
    {
        lock (gate)
        {
            return bookings.Any(booking =>
                (booking.ClientId == clientId || venueIds.Contains(booking.VenueId, StringComparer.Ordinal))
                && booking.Status is "pending_payment" or "confirmed"
                && string.CompareOrdinal(booking.Date, today) >= 0);
        }
    }

    // Las reservas se conservan para el dueño del salón, sin datos de quien borró su cuenta.
    internal void AnonymizeClient(string clientId, string tombstone, DateTime now)
    {
        lock (gate)
        {
            foreach (var key in idempotentBookings.Where(pair => pair.Value.ClientId == clientId).Select(pair => pair.Key).ToArray()) idempotentBookings.Remove(key);
            for (var index = 0; index < bookings.Count; index++)
            {
                var booking = bookings[index];
                if (booking.ClientId != clientId) continue;
                bookings[index] = new Booking
                {
                    Id = booking.Id,
                    ClientId = tombstone,
                    IdempotencyKey = string.Empty,
                    ClientName = VirGo.Application.Auth.DeletedAccount.DisplayName,
                    QuoteId = booking.QuoteId,
                    EventId = booking.EventId,
                    VenueId = booking.VenueId,
                    VenueName = booking.VenueName,
                    Date = booking.Date,
                    Hours = booking.Hours,
                    Total = booking.Total,
                    Deposit = booking.Deposit,
                    Folio = booking.Folio,
                    Status = booking.Status,
                    CreatedAt = booking.CreatedAt,
                    UpdatedAt = now
                };
            }
        }
    }

    public Task<IReadOnlyList<Booking>> ListVisibleAsync(string userId, IReadOnlyCollection<string> venueIds, PageRequest? page = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        page ??= PageRequest.First;
        lock (gate)
        {
            return Task.FromResult<IReadOnlyList<Booking>>(bookings.Where(booking => booking.ClientId == userId || venueIds.Contains(booking.VenueId, StringComparer.Ordinal))
                .OrderByDescending(booking => booking.CreatedAt).ThenBy(booking => booking.Id, StringComparer.Ordinal)
                .Skip(page.Skip).Take(page.Fetch).ToArray());
        }
    }

    public Task<Booking?> FindVisibleAsync(string id, string userId, IReadOnlyCollection<string> venueIds, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate) return Task.FromResult(bookings.FirstOrDefault(booking => booking.Id == id && (booking.ClientId == userId || venueIds.Contains(booking.VenueId, StringComparer.Ordinal))));
    }

    public Task<Booking?> FindByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate) return Task.FromResult(bookings.FirstOrDefault(booking => booking.Id == id));
    }

    public Task<Booking?> FindByFolioVisibleAsync(string folio, string userId, IReadOnlyCollection<string> venueIds, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate) return Task.FromResult(bookings.FirstOrDefault(booking => booking.Folio == folio && (booking.ClientId == userId || venueIds.Contains(booking.VenueId, StringComparer.Ordinal))));
    }

    public Task<Booking?> FindByIdempotencyKeyAsync(string clientId, string idempotencyKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            idempotentBookings.TryGetValue(Key(clientId, idempotencyKey), out var booking);
            return Task.FromResult(booking);
        }
    }

    public Task<string> NextFolioAsync(int year, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            folios[year] = folios.GetValueOrDefault(year) + 1;
            return Task.FromResult($"VG-{year:D4}-{folios[year]:D4}");
        }
    }

    public Task AddAsync(Booking booking, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (idempotentBookings.ContainsKey(Key(booking.ClientId, booking.IdempotencyKey)))
            {
                throw new DuplicateBookingIdempotencyException();
            }

            bookings.Add(booking);
            idempotentBookings[Key(booking.ClientId, booking.IdempotencyKey)] = booking;
        }

        return Task.CompletedTask;
    }

    public Task<BookingStatusUpdateResult> UpdateStatusAsync(string id, IReadOnlyCollection<string> ownedVenueIds, string status, DateTime now, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            var index = bookings.FindIndex(item => item.Id == id);
            if (index < 0) return Task.FromResult(BookingStatusUpdateResult.NotFound);
            var booking = bookings[index];
            if (!ownedVenueIds.Contains(booking.VenueId, StringComparer.Ordinal)) return Task.FromResult(BookingStatusUpdateResult.Forbidden);
            var refund = 0m;
            if (booking.Status == "pending_payment" && status == "confirmed")
            {
                if (!DateOnly.TryParseExact(booking.Date, "yyyy-MM-dd", out var date) || !availability.TryBook(booking.VenueId, date, booking.Id)) return Task.FromResult(BookingStatusUpdateResult.DateUnavailable);
            }
            else if (booking.Status == "pending_payment" && status == "cancelled") { }
            else if (booking.Status == "confirmed" && status == "cancelled")
            {
                if (!DateOnly.TryParseExact(booking.Date, "yyyy-MM-dd", out var date) || !availability.RemoveBooking(booking.VenueId, date, booking.Id)) return Task.FromResult(BookingStatusUpdateResult.DateMismatch);
                refund = booking.Deposit;
            }
            else return Task.FromResult(BookingStatusUpdateResult.InvalidTransition);
            bookings[index] = CopyWithStatus(booking, status, now, status == "cancelled" ? now : null, status == "cancelled" ? refund : null);
            idempotentBookings[Key(booking.ClientId, booking.IdempotencyKey)] = bookings[index];
            return Task.FromResult(BookingStatusUpdateResult.Updated);
        }
    }

    internal bool HasActiveForVenue(string venueId, string today)
    {
        lock (gate) return bookings.Any(booking => booking.VenueId == venueId
            && booking.Status is "pending_payment" or "confirmed"
            && string.CompareOrdinal(booking.Date, today) >= 0);
    }

    private static Booking CopyWithStatus(Booking booking, string status, DateTime now, DateTime? cancellationAt, decimal? cancellationRefund) => new()
    {
        Id = booking.Id, ClientId = booking.ClientId, IdempotencyKey = booking.IdempotencyKey, ClientName = booking.ClientName,
        QuoteId = booking.QuoteId, EventId = booking.EventId, VenueId = booking.VenueId, VenueName = booking.VenueName,
        Date = booking.Date, Hours = booking.Hours, Total = booking.Total, Deposit = booking.Deposit, Folio = booking.Folio,
        Status = status, CreatedAt = booking.CreatedAt, UpdatedAt = now, CancellationAt = cancellationAt, CancellationRefund = cancellationRefund
    };

    private static string Key(string clientId, string idempotencyKey) => $"{clientId}\u001f{idempotencyKey}";
}

public sealed class MongoVenueRepository(IMongoDatabase database) : IVenueRepository
{
    private readonly IMongoCollection<BsonDocument> venues = database.GetCollection<BsonDocument>("venues");
    private readonly IMongoCollection<BsonDocument> bookings = database.GetCollection<BsonDocument>("bookings");
    private readonly IMongoCollection<BsonDocument> quotes = database.GetCollection<BsonDocument>("quotes");
    private readonly IMongoCollection<BsonDocument> venueDates = database.GetCollection<BsonDocument>("venueDates");
    private readonly IMongoCollection<BsonDocument> favorites = database.GetCollection<BsonDocument>("favorites");
    private readonly IMongoClient client = database.Client;

    public async Task<IReadOnlyList<Venue>> ListPublishedAsync(string? zone, string? category, PageRequest? page = null, CancellationToken cancellationToken = default)
    {
        page ??= PageRequest.First;
        var filters = new List<FilterDefinition<BsonDocument>>
        {
            Builders<BsonDocument>.Filter.Eq("status", "published")
        };
        if (!string.IsNullOrWhiteSpace(zone))
        {
            filters.Add(Builders<BsonDocument>.Filter.Eq("zone", zone));
        }
        if (!string.IsNullOrWhiteSpace(category))
        {
            filters.Add(Builders<BsonDocument>.Filter.AnyEq("categories", category));
        }

        var documents = await venues.Find(Builders<BsonDocument>.Filter.And(filters))
            .Sort(Builders<BsonDocument>.Sort.Ascending("_id"))
            .Skip(page.Skip)
            .Limit(page.Fetch)
            .ToListAsync(cancellationToken);
        return documents.Select(Map).ToArray();
    }

    public async Task<IReadOnlyList<NearbyVenue>> ListNearbyAsync(GeoQuery near, string? zone, string? category, PageRequest? page = null, CancellationToken cancellationToken = default)
    {
        page ??= PageRequest.First;
        var query = new BsonDocument("status", "published");
        if (!string.IsNullOrWhiteSpace(zone)) query["zone"] = zone;
        if (!string.IsNullOrWhiteSpace(category)) query["categories"] = category;
        var pipeline = new[]
        {
            new BsonDocument("$geoNear", new BsonDocument
            {
                ["near"] = new BsonDocument { ["type"] = "Point", ["coordinates"] = new BsonArray { near.Longitude, near.Latitude } },
                ["distanceField"] = "distanceKm",
                ["distanceMultiplier"] = 0.001,
                ["maxDistance"] = near.RadiusKm * 1000,
                ["spherical"] = true,
                ["key"] = "location",
                ["query"] = query
            }),
            new BsonDocument("$sort", new BsonDocument { ["distanceKm"] = 1, ["_id"] = 1 }),
            new BsonDocument("$skip", page.Skip),
            new BsonDocument("$limit", page.Fetch)
        };
        var documents = await venues.Aggregate<BsonDocument>(pipeline, cancellationToken: cancellationToken).ToListAsync(cancellationToken);
        return documents.Select(document => new NearbyVenue(Map(document), document["distanceKm"].ToDouble())).ToArray();
    }

    public async Task<Venue?> FindPublishedAsync(string id, CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("_id", id),
            Builders<BsonDocument>.Filter.Eq("status", "published"));
        var document = await venues.Find(filter).FirstOrDefaultAsync(cancellationToken);
        return document is null ? null : Map(document);
    }

    public async Task<IReadOnlyList<Venue>> ListOwnedAsync(string ownerId, CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("ownerId", ownerId),
            Builders<BsonDocument>.Filter.Ne("status", "deleted"));
        var documents = await venues.Find(filter).Limit(100).ToListAsync(cancellationToken);
        return documents.Select(Map).ToArray();
    }

    public async Task<Venue> CreateAsync(CreateVenueCommand command, CancellationToken cancellationToken = default)
    {
        var id = Guid.NewGuid().ToString("D");
        var now = DateTime.UtcNow;
        var document = new BsonDocument
        {
            ["_id"] = id,
            ["ownerId"] = command.OwnerId,
            ["name"] = command.Name,
            ["shortName"] = command.ShortName,
            ["description"] = command.Description,
            ["address"] = command.Address,
            ["zone"] = command.Zone,
            ["capacity"] = command.Capacity,
            ["price"] = new BsonDocument
            {
                ["base"] = new BsonDecimal128(command.BasePrice),
                ["unit"] = command.PriceUnit,
                ["minHours"] = command.MinimumHours
            },
            ["services"] = new BsonArray(command.Services.Select(service => new BsonDocument
            {
                ["name"] = service.Name,
                ["included"] = service.Included,
                ["price"] = new BsonDecimal128(service.Price)
            })),
            ["photos"] = new BsonArray(command.Photos.Select(photo => new BsonDocument
            {
                ["url"] = photo.Url,
                ["order"] = photo.Order
            })),
            ["categories"] = new BsonArray(command.Categories),
            ["amenities"] = new BsonArray(command.Amenities),
            ["rating"] = new BsonDocument { ["average"] = 0m, ["count"] = 0 },
            ["verified"] = false,
            ["status"] = "draft",
            ["createdAt"] = new BsonDateTime(now),
            ["updatedAt"] = new BsonDateTime(now)
        };

        if (command.Coordinates is not null)
        {
            document["location"] = new BsonDocument
            {
                ["type"] = "Point",
                ["coordinates"] = new BsonArray(command.Coordinates.Select(value => new BsonDouble(value)))
            };
        }

        await venues.InsertOneAsync(document, cancellationToken: cancellationToken);
        return Map(document);
    }

    public async Task<Venue?> UpdateAsync(PatchVenueCommand command, CancellationToken cancellationToken = default)
    {
        var updates = new List<UpdateDefinition<BsonDocument>>();
        var updateBuilder = Builders<BsonDocument>.Update;
        if (command.Name is not null) updates.Add(updateBuilder.Set("name", command.Name));
        if (command.ShortName is not null) updates.Add(updateBuilder.Set("shortName", command.ShortName));
        if (command.Description is not null) updates.Add(updateBuilder.Set("description", command.Description));
        if (command.Address is not null) updates.Add(updateBuilder.Set("address", command.Address));
        if (command.Zone is not null) updates.Add(updateBuilder.Set("zone", command.Zone));
        if (command.Coordinates is not null)
        {
            updates.Add(updateBuilder.Set("location", new BsonDocument
            {
                ["type"] = "Point",
                ["coordinates"] = new BsonArray(command.Coordinates.Select(value => new BsonDouble(value)))
            }));
        }
        if (command.Capacity is not null) updates.Add(updateBuilder.Set("capacity", command.Capacity.Value));
        if (command.BasePrice is not null) updates.Add(updateBuilder.Set("price.base", new BsonDecimal128(command.BasePrice.Value)));
        if (command.PriceUnit is not null) updates.Add(updateBuilder.Set("price.unit", command.PriceUnit));
        if (command.MinimumHours is not null) updates.Add(updateBuilder.Set("price.minHours", command.MinimumHours.Value));
        if (command.Services is not null) updates.Add(updateBuilder.Set("services", new BsonArray(command.Services.Select(service => new BsonDocument
        {
            ["name"] = service.Name,
            ["included"] = service.Included,
            ["price"] = new BsonDecimal128(service.Price)
        }))));
        if (command.Photos is not null) updates.Add(updateBuilder.Set("photos", new BsonArray(command.Photos.Select(photo => new BsonDocument
        {
            ["url"] = photo.Url,
            ["order"] = photo.Order
        }))));
        if (command.Categories is not null) updates.Add(updateBuilder.Set("categories", new BsonArray(command.Categories)));
        if (command.Amenities is not null) updates.Add(updateBuilder.Set("amenities", new BsonArray(command.Amenities)));
        updates.Add(updateBuilder.Set("updatedAt", new BsonDateTime(DateTime.UtcNow)));

        var filter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("_id", command.VenueId),
            Builders<BsonDocument>.Filter.Eq("ownerId", command.OwnerId),
            Builders<BsonDocument>.Filter.Ne("status", "deleted"));
        var document = await venues.FindOneAndUpdateAsync(filter, updateBuilder.Combine(updates),
            new FindOneAndUpdateOptions<BsonDocument> { ReturnDocument = ReturnDocument.After }, cancellationToken);
        return document is null ? null : Map(document);
    }

    public async Task<Venue?> PublishAsync(string venueId, string ownerId, CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("_id", venueId),
            Builders<BsonDocument>.Filter.Eq("ownerId", ownerId),
            Builders<BsonDocument>.Filter.Ne("status", "deleted"));
        var now = DateTime.UtcNow;
        var update = Builders<BsonDocument>.Update.Set("status", "published")
            .Set("publishedAt", new BsonDateTime(now))
            .Set("updatedAt", new BsonDateTime(now));
        var document = await venues.FindOneAndUpdateAsync(filter, update,
            new FindOneAndUpdateOptions<BsonDocument> { ReturnDocument = ReturnDocument.After }, cancellationToken);
        return document is null ? null : Map(document);
    }

    public async Task<VenueDeletionResult> DeleteAsync(string venueId, string ownerId, string todayMexico, DateTime now, CancellationToken cancellationToken = default)
    {
        using var session = await client.StartSessionAsync(cancellationToken: cancellationToken);
        return await session.WithTransactionAsync(async (transaction, token) =>
        {
            var ownedVenue = Builders<BsonDocument>.Filter.And(
                Builders<BsonDocument>.Filter.Eq("_id", venueId),
                Builders<BsonDocument>.Filter.Eq("ownerId", ownerId),
                Builders<BsonDocument>.Filter.Ne("status", "deleted"));
            if (await venues.Find(transaction, ownedVenue).FirstOrDefaultAsync(token) is null) return VenueDeletionResult.NotFound;

            var activeBooking = Builders<BsonDocument>.Filter.And(
                Builders<BsonDocument>.Filter.Eq("venue.venueId", venueId),
                Builders<BsonDocument>.Filter.In("status", ["pending_payment", "confirmed"]),
                Builders<BsonDocument>.Filter.Gte("date", todayMexico));
            if (await bookings.Find(transaction, activeBooking).Limit(1).AnyAsync(token)) return VenueDeletionResult.ActiveBookings;

            var updated = await venues.UpdateOneAsync(transaction, ownedVenue,
                Builders<BsonDocument>.Update.Set("status", "deleted")
                    .Set("deletedAt", new BsonDateTime(now))
                    .Set("updatedAt", new BsonDateTime(now)), cancellationToken: token);
            if (updated.ModifiedCount != 1) return VenueDeletionResult.NotFound;

            var futureBlocks = Builders<BsonDocument>.Filter.And(
                Builders<BsonDocument>.Filter.Eq("venueId", venueId),
                Builders<BsonDocument>.Filter.Eq("kind", "blocked"),
                Builders<BsonDocument>.Filter.Gt("date", todayMexico));
            await venueDates.DeleteManyAsync(transaction, futureBlocks, cancellationToken: token);

            var openVenueQuotes = Builders<BsonDocument>.Filter.And(
                Builders<BsonDocument>.Filter.Eq("target.type", "venue"),
                Builders<BsonDocument>.Filter.Eq("target.id", venueId),
                Builders<BsonDocument>.Filter.In("status", ["sent", "answered"]));
            await quotes.UpdateManyAsync(transaction, openVenueQuotes,
                Builders<BsonDocument>.Update.Set("status", "expired").Set("updatedAt", new BsonDateTime(now)), cancellationToken: token);

            var venueFavorites = Builders<BsonDocument>.Filter.And(
                Builders<BsonDocument>.Filter.Eq("targetType", "venue"),
                Builders<BsonDocument>.Filter.Eq("targetId", venueId));
            await favorites.DeleteManyAsync(transaction, venueFavorites, cancellationToken: token);
            return VenueDeletionResult.Deleted;
        }, cancellationToken: cancellationToken);
    }

    public async Task<VenueUnpublishResult> UnpublishAsync(string venueId, string ownerId, DateTime now, CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("_id", venueId),
            Builders<BsonDocument>.Filter.Eq("ownerId", ownerId),
            Builders<BsonDocument>.Filter.Eq("status", "published"));
        var current = await venues.Find(filter).FirstOrDefaultAsync(cancellationToken);
        if (current is null)
        {
            var ownedVenueFilter = Builders<BsonDocument>.Filter.And(
                Builders<BsonDocument>.Filter.Eq("_id", venueId),
                Builders<BsonDocument>.Filter.Eq("ownerId", ownerId),
                Builders<BsonDocument>.Filter.Ne("status", "deleted"));
            return await venues.Find(ownedVenueFilter).AnyAsync(cancellationToken) ? VenueUnpublishResult.NotPublished : VenueUnpublishResult.NotFound;
        }

        var publishedAt = current.TryGetValue("publishedAt", out var existingPublishedAt) && existingPublishedAt.IsBsonDateTime
            ? existingPublishedAt.AsBsonDateTime
            : new BsonDateTime(now);
        var update = Builders<BsonDocument>.Update.Set("status", "draft")
            .Set("publishedAt", publishedAt)
            .Set("updatedAt", new BsonDateTime(now));
        var document = await venues.FindOneAndUpdateAsync(filter, update,
            new FindOneAndUpdateOptions<BsonDocument> { ReturnDocument = ReturnDocument.After }, cancellationToken);
        if (document is not null) return VenueUnpublishResult.Unpublished;

        var owned = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("_id", venueId),
            Builders<BsonDocument>.Filter.Eq("ownerId", ownerId),
            Builders<BsonDocument>.Filter.Ne("status", "deleted"));
        return await venues.Find(owned).AnyAsync(cancellationToken) ? VenueUnpublishResult.NotPublished : VenueUnpublishResult.NotFound;
    }

    private static Venue Map(BsonDocument document) => new()
    {
        Id = document.GetValue("_id").AsString,
        OwnerId = document.GetValue("ownerId").AsString,
        Name = document.GetValue("name").AsString,
        ShortName = document.GetValue("shortName").AsString,
        Description = document.GetValue("description").AsString,
        Address = document.GetValue("address").AsString,
        Zone = document.GetValue("zone").AsString,
        Capacity = document.GetValue("capacity").ToInt32(),
        BasePrice = document["price"].AsBsonDocument["base"].ToDecimal(),
        PriceUnit = document["price"].AsBsonDocument["unit"].AsString,
        MinimumHours = document["price"].AsBsonDocument["minHours"].ToInt32(),
        Categories = document["categories"].AsBsonArray.Select(value => value.AsString).ToArray(),
        Amenities = document.TryGetValue("amenities", out var amenities) && amenities.IsBsonArray
            ? amenities.AsBsonArray.Select(value => value.AsString).ToArray()
            : [],
        Photos = document["photos"].AsBsonArray.Select(value => value.AsBsonDocument["url"].AsString).ToArray(),
        Status = document.GetValue("status").AsString,
        RatingAverage = document["rating"].AsBsonDocument["average"].ToDecimal(),
        RatingCount = document["rating"].AsBsonDocument["count"].ToInt32(),
        DeletedAt = document.TryGetValue("deletedAt", out var deletedAt) && deletedAt.IsBsonDateTime ? deletedAt.AsBsonDateTime.ToUniversalTime() : null,
        PublishedAt = document.TryGetValue("publishedAt", out var publishedAt) && publishedAt.IsBsonDateTime ? publishedAt.AsBsonDateTime.ToUniversalTime() : null,
        Coordinates = ReadCoordinates(document)
    };

    private static double[]? ReadCoordinates(BsonDocument document) =>
        document.TryGetValue("location", out var location)
        && location.IsBsonDocument
        && location.AsBsonDocument.TryGetValue("coordinates", out var coordinates)
        && coordinates.IsBsonArray
        && coordinates.AsBsonArray.Count == 2
            ? coordinates.AsBsonArray.Select(value => value.ToDouble()).ToArray()
            : null;
}

public sealed class MongoQuoteRepository(IMongoDatabase database) : IQuoteRepository
{
    private readonly IMongoCollection<BsonDocument> quotes = database.GetCollection<BsonDocument>("quotes");

    public Task AddAsync(Quote quote, CancellationToken cancellationToken = default)
    {
        var document = new BsonDocument
        {
            ["_id"] = quote.Id,
            ["clientId"] = quote.ClientId,
            ["clientName"] = quote.ClientName,
            ["target"] = new BsonDocument
            {
                ["type"] = quote.TargetType,
                ["id"] = quote.TargetId,
                ["name"] = quote.TargetName
            },
            ["eventType"] = quote.EventType,
            ["eventDate"] = quote.EventDate,
            ["guests"] = quote.Guests,
            ["requestedServices"] = new BsonArray(quote.RequestedServices),
            ["status"] = quote.Status,
            ["createdAt"] = new BsonDateTime(quote.CreatedAt),
            ["updatedAt"] = new BsonDateTime(quote.UpdatedAt)
        };
        if (quote.EventId is not null)
        {
            document["eventId"] = quote.EventId;
        }
        if (quote.Message is not null)
        {
            document["message"] = quote.Message;
        }
        if (quote.Response is not null)
        {
            document["response"] = QuoteResponseDocument.From(quote.Response, quote.UpdatedAt);
        }

        return quotes.InsertOneAsync(document, cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<Quote>> ListVisibleAsync(string clientId, IReadOnlyCollection<string> targetIds, PageRequest? page = null, CancellationToken cancellationToken = default)
    {
        page ??= PageRequest.First;
        var filters = new List<FilterDefinition<BsonDocument>> { Builders<BsonDocument>.Filter.Eq("clientId", clientId) };
        if (targetIds.Count > 0) filters.Add(Builders<BsonDocument>.Filter.In("target.id", targetIds));
        var documents = await quotes.Find(Builders<BsonDocument>.Filter.Or(filters))
            .Sort(Builders<BsonDocument>.Sort.Descending("createdAt").Ascending("_id"))
            .Skip(page.Skip)
            .Limit(page.Fetch)
            .ToListAsync(cancellationToken);
        return documents.Select(Map).ToArray();
    }

    public async Task<Quote?> FindVisibleAsync(string id, string clientId, IReadOnlyCollection<string> targetIds, CancellationToken cancellationToken = default)
    {
        var visibility = Builders<BsonDocument>.Filter.Eq("clientId", clientId);
        if (targetIds.Count > 0) visibility = Builders<BsonDocument>.Filter.Or(visibility, Builders<BsonDocument>.Filter.In("target.id", targetIds));
        var filter = Builders<BsonDocument>.Filter.And(Builders<BsonDocument>.Filter.Eq("_id", id), visibility);
        var document = await quotes.Find(filter).FirstOrDefaultAsync(cancellationToken);
        return document is null ? null : Map(document);
    }

    public async Task<Quote?> FindByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var document = await quotes.Find(Builders<BsonDocument>.Filter.Eq("_id", id)).FirstOrDefaultAsync(cancellationToken);
        return document is null ? null : Map(document);
    }

    public async Task<Quote?> UpdateAsync(Quote quote, string expectedStatus, CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.And(Builders<BsonDocument>.Filter.Eq("_id", quote.Id), Builders<BsonDocument>.Filter.Eq("status", expectedStatus));
        var update = Builders<BsonDocument>.Update.Set("status", quote.Status).Set("updatedAt", new BsonDateTime(quote.UpdatedAt));
        // Solo al responder se escribe la respuesta; aceptar, rechazar o vencer conserva la guardada
        // (y su answeredAt).
        if (quote.Response is not null && quote.Status == "answered")
        {
            update = update.Set("response", QuoteResponseDocument.From(quote.Response, quote.UpdatedAt));
        }
        var result = await quotes.UpdateOneAsync(filter, update, cancellationToken: cancellationToken);
        return result.ModifiedCount == 0 ? null : quote;
    }

    public async Task<Quote?> AcceptAsync(Quote quote, string expectedStatus, string idempotencyKey, CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("_id", quote.Id),
            Builders<BsonDocument>.Filter.Eq("status", expectedStatus));
        var update = Builders<BsonDocument>.Update
            .Set("status", quote.Status)
            .Set("updatedAt", new BsonDateTime(quote.UpdatedAt))
            .Set("acceptanceIdempotencyKey", idempotencyKey);
        var result = await quotes.UpdateOneAsync(filter, update, cancellationToken: cancellationToken);
        if (result.ModifiedCount == 0) return null;
        return new Quote
        {
            Id = quote.Id,
            ClientId = quote.ClientId,
            ClientName = quote.ClientName,
            TargetType = quote.TargetType,
            TargetId = quote.TargetId,
            TargetName = quote.TargetName,
            EventId = quote.EventId,
            EventType = quote.EventType,
            EventDate = quote.EventDate,
            Guests = quote.Guests,
            RequestedServices = quote.RequestedServices,
            Message = quote.Message,
            Response = quote.Response,
            Status = quote.Status,
            AcceptanceIdempotencyKey = idempotencyKey,
            CreatedAt = quote.CreatedAt,
            UpdatedAt = quote.UpdatedAt
        };
    }

    private static Quote Map(BsonDocument document)
    {
        var target = document.GetValue("target", new BsonDocument()).AsBsonDocument;
        return new Quote
        {
            Id = document.GetValue("_id").AsString,
            ClientId = document.GetValue("clientId").AsString,
            ClientName = document.GetValue("clientName", "").AsString,
            TargetType = target.GetValue("type", "venue").AsString,
            TargetId = target.GetValue("id", "").AsString,
            TargetName = target.GetValue("name", "").AsString,
            EventId = document.TryGetValue("eventId", out var eventId) ? eventId.AsString : null,
            EventType = document.GetValue("eventType", "Otro").AsString,
            EventDate = document.GetValue("eventDate", "").AsString,
            Guests = document.GetValue("guests", 0).ToInt32(),
            RequestedServices = document.GetValue("requestedServices", new BsonArray()).AsBsonArray.Select(value => value.AsString).ToArray(),
            Message = document.TryGetValue("message", out var message) ? message.AsString : null,
            Response = document.TryGetValue("response", out var response) && response.IsBsonDocument ? QuoteResponseDocument.To(response.AsBsonDocument) : null,
            Status = document.GetValue("status", "sent").AsString,
            AcceptanceIdempotencyKey = document.TryGetValue("acceptanceIdempotencyKey", out var key) ? key.AsString : null,
            CreatedAt = document.GetValue("createdAt").ToUniversalTime(),
            UpdatedAt = document.GetValue("updatedAt").ToUniversalTime()
        };
    }

}

public sealed class MongoBookingRepository(IMongoDatabase database) : IBookingRepository
{
    private readonly IMongoCollection<BsonDocument> bookings = database.GetCollection<BsonDocument>("bookings");
    private readonly IMongoCollection<BsonDocument> counters = database.GetCollection<BsonDocument>("counters");
    private readonly IMongoCollection<BsonDocument> venues = database.GetCollection<BsonDocument>("venues");
    private readonly IMongoCollection<BsonDocument> venueDates = database.GetCollection<BsonDocument>("venueDates");
    private readonly IMongoClient client = database.Client;

    public async Task<IReadOnlyList<Booking>> ListVisibleAsync(string userId, IReadOnlyCollection<string> venueIds, PageRequest? page = null, CancellationToken cancellationToken = default)
    {
        page ??= PageRequest.First;
        var filters = new List<FilterDefinition<BsonDocument>> { Builders<BsonDocument>.Filter.Eq("clientId", userId) };
        if (venueIds.Count > 0) filters.Add(Builders<BsonDocument>.Filter.In("venue.venueId", venueIds));
        var documents = await bookings.Find(Builders<BsonDocument>.Filter.Or(filters))
            .Sort(Builders<BsonDocument>.Sort.Descending("createdAt").Ascending("_id"))
            .Skip(page.Skip)
            .Limit(page.Fetch)
            .ToListAsync(cancellationToken);
        return documents.Select(Map).ToArray();
    }

    public async Task<Booking?> FindVisibleAsync(string id, string userId, IReadOnlyCollection<string> venueIds, CancellationToken cancellationToken = default)
    {
        var visibility = Builders<BsonDocument>.Filter.Eq("clientId", userId);
        if (venueIds.Count > 0) visibility = Builders<BsonDocument>.Filter.Or(visibility, Builders<BsonDocument>.Filter.In("venue.venueId", venueIds));
        var filter = Builders<BsonDocument>.Filter.And(Builders<BsonDocument>.Filter.Eq("_id", id), visibility);
        var document = await bookings.Find(filter).FirstOrDefaultAsync(cancellationToken);
        return document is null ? null : Map(document);
    }

    public async Task<Booking?> FindByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var document = await bookings.Find(Builders<BsonDocument>.Filter.Eq("_id", id)).FirstOrDefaultAsync(cancellationToken);
        return document is null ? null : Map(document);
    }

    public async Task<Booking?> FindByFolioVisibleAsync(string folio, string userId, IReadOnlyCollection<string> venueIds, CancellationToken cancellationToken = default)
    {
        var visibility = Builders<BsonDocument>.Filter.Eq("clientId", userId);
        if (venueIds.Count > 0) visibility = Builders<BsonDocument>.Filter.Or(visibility, Builders<BsonDocument>.Filter.In("venue.venueId", venueIds));
        var filter = Builders<BsonDocument>.Filter.And(Builders<BsonDocument>.Filter.Eq("folio", folio), visibility);
        var document = await bookings.Find(filter).FirstOrDefaultAsync(cancellationToken);
        return document is null ? null : Map(document);
    }

    public async Task<Booking?> FindByIdempotencyKeyAsync(string clientId, string idempotencyKey, CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("clientId", clientId),
            Builders<BsonDocument>.Filter.Eq("idempotencyKey", idempotencyKey));
        var document = await bookings.Find(filter).FirstOrDefaultAsync(cancellationToken);
        return document is null ? null : Map(document);
    }

    public async Task<string> NextFolioAsync(int year, CancellationToken cancellationToken = default)
    {
        var counterId = $"folio-{year:D4}";
        var filter = Builders<BsonDocument>.Filter.Eq("_id", counterId);
        var update = Builders<BsonDocument>.Update.Inc("next", 1);
        var options = new FindOneAndUpdateOptions<BsonDocument>
        {
            IsUpsert = true,
            ReturnDocument = ReturnDocument.After
        };
        var counter = await counters.FindOneAndUpdateAsync(filter, update, options, cancellationToken);
        return $"VG-{year:D4}-{counter["next"].ToInt32():D4}";
    }

    public async Task AddAsync(Booking booking, CancellationToken cancellationToken = default)
    {
        var document = new BsonDocument
        {
            ["_id"] = booking.Id,
            ["folio"] = booking.Folio,
            ["clientId"] = booking.ClientId,
            ["idempotencyKey"] = booking.IdempotencyKey,
            ["clientName"] = booking.ClientName,
            ["venue"] = new BsonDocument
            {
                ["venueId"] = booking.VenueId,
                ["name"] = booking.VenueName,
                ["photoUrl"] = string.Empty
            },
            ["date"] = booking.Date,
            ["hours"] = booking.Hours,
            ["total"] = new Decimal128(booking.Total),
            ["deposit"] = new Decimal128(booking.Deposit),
            ["status"] = booking.Status,
            ["payments"] = new BsonArray(),
            ["createdAt"] = new BsonDateTime(booking.CreatedAt),
            ["updatedAt"] = new BsonDateTime(booking.UpdatedAt)
        };
        if (booking.QuoteId is not null)
        {
            document["quoteId"] = booking.QuoteId;
        }
        if (booking.EventId is not null)
        {
            document["eventId"] = booking.EventId;
        }

        try
        {
            await bookings.InsertOneAsync(document, cancellationToken: cancellationToken);
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Code == 11000)
        {
            throw new DuplicateBookingIdempotencyException();
        }
    }

    public async Task<BookingStatusUpdateResult> UpdateStatusAsync(string id, IReadOnlyCollection<string> ownedVenueIds, string status, DateTime now, CancellationToken cancellationToken = default)
    {
        using var session = await client.StartSessionAsync(cancellationToken: cancellationToken);
        try
        {
            return await session.WithTransactionAsync(async (transaction, token) =>
            {
                var booking = await bookings.Find(transaction, Builders<BsonDocument>.Filter.Eq("_id", id)).FirstOrDefaultAsync(token);
                if (booking is null) return BookingStatusUpdateResult.NotFound;
                var venueId = booking["venue"].AsBsonDocument["venueId"].AsString;
                if (!ownedVenueIds.Contains(venueId, StringComparer.Ordinal)) return BookingStatusUpdateResult.Forbidden;
                var currentStatus = booking["status"].AsString;
                var date = booking["date"].AsString;
                var dateFilter = Builders<BsonDocument>.Filter.And(
                    Builders<BsonDocument>.Filter.Eq("venueId", venueId),
                    Builders<BsonDocument>.Filter.Eq("date", date),
                    Builders<BsonDocument>.Filter.Eq("bookingId", id));
                decimal refund;
                if (currentStatus == "pending_payment" && status == "confirmed")
                {
                    var occupied = await venueDates.Find(transaction, Builders<BsonDocument>.Filter.And(
                        Builders<BsonDocument>.Filter.Eq("venueId", venueId), Builders<BsonDocument>.Filter.Eq("date", date))).AnyAsync(token);
                    if (occupied) return BookingStatusUpdateResult.DateUnavailable;
                    await venueDates.InsertOneAsync(transaction, new BsonDocument
                    {
                        ["_id"] = Guid.NewGuid().ToString("D"), ["venueId"] = venueId, ["date"] = date,
                        ["kind"] = "booked", ["bookingId"] = id
                    }, cancellationToken: token);
                    refund = 0;
                }
                else if (currentStatus == "pending_payment" && status == "cancelled") refund = 0;
                else if (currentStatus == "confirmed" && status == "cancelled")
                {
                    var removed = await venueDates.DeleteOneAsync(transaction, dateFilter, cancellationToken: token);
                    if (removed.DeletedCount != 1) return BookingStatusUpdateResult.DateMismatch;
                    refund = booking.GetValue("deposit", 0).ToDecimal();
                }
                else return BookingStatusUpdateResult.InvalidTransition;

                var filter = Builders<BsonDocument>.Filter.And(Builders<BsonDocument>.Filter.Eq("_id", id), Builders<BsonDocument>.Filter.Eq("status", currentStatus));
                var update = Builders<BsonDocument>.Update.Set("status", status).Set("updatedAt", new BsonDateTime(now));
                if (status == "cancelled") update = update.Set("cancellation", new BsonDocument { ["at"] = new BsonDateTime(now), ["refund"] = new Decimal128(refund) });
                var updated = await bookings.UpdateOneAsync(transaction, filter, update, cancellationToken: token);
                return updated.ModifiedCount == 1 ? BookingStatusUpdateResult.Updated : BookingStatusUpdateResult.InvalidTransition;
            }, cancellationToken: cancellationToken);
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Code == 11000)
        {
            return BookingStatusUpdateResult.DateUnavailable;
        }
    }

    private static Booking Map(BsonDocument document) => new()
    {
        Id = document.GetValue("_id").AsString,
        ClientId = document.GetValue("clientId").AsString,
        IdempotencyKey = document.GetValue("idempotencyKey").AsString,
        ClientName = document.GetValue("clientName").AsString,
        QuoteId = document.TryGetValue("quoteId", out var quoteId) && quoteId.IsString ? quoteId.AsString : null,
        EventId = document.TryGetValue("eventId", out var eventId) && eventId.IsString ? eventId.AsString : null,
        VenueId = document["venue"].AsBsonDocument["venueId"].AsString,
        VenueName = document["venue"].AsBsonDocument["name"].AsString,
        Date = document.GetValue("date").AsString,
        Hours = document.GetValue("hours").ToInt32(),
        Total = document.GetValue("total").ToDecimal(),
        Deposit = document.GetValue("deposit").ToDecimal(),
        Folio = document.GetValue("folio").AsString,
        Status = document.GetValue("status").AsString,
        CreatedAt = document.GetValue("createdAt").AsBsonDateTime.ToUniversalTime(),
        UpdatedAt = document.GetValue("updatedAt").AsBsonDateTime.ToUniversalTime(),
        CancellationAt = document.TryGetValue("cancellation", out var cancellation) && cancellation.IsBsonDocument && cancellation.AsBsonDocument.TryGetValue("at", out var at) ? at.AsBsonDateTime.ToUniversalTime() : null,
        CancellationRefund = document.TryGetValue("cancellation", out cancellation) && cancellation.IsBsonDocument && cancellation.AsBsonDocument.TryGetValue("refund", out var refund) ? refund.ToDecimal() : null
    };
}
