using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Application.Common;
using VirGo.Application.Marketplace;
using VirGo.Application.Providers;
using VirGo.Domain.Auth;
using VirGo.Domain.Marketplace;
using VirGo.Domain.Providers;

namespace VirGo.UnitTests;

public sealed class ReviewHandlerTests
{
    [Fact]
    public async Task CreateReviewRequiresAnOwnedConfirmedBookingBeforeUtcEventDate()
    {
        var now = new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);
        var clientId = Guid.NewGuid().ToString("D");
        var venueId = Guid.NewGuid().ToString("D");
        var booking = new Booking
        {
            Id = Guid.NewGuid().ToString("D"),
            ClientId = clientId,
            IdempotencyKey = Guid.NewGuid().ToString("N"),
            ClientName = "Cliente",
            VenueId = venueId,
            VenueName = "Salón",
            Date = "2026-12-06",
            Hours = 4,
            Total = 10000m,
            Deposit = 3000m,
            Folio = "VG-2026-0001",
            Status = "confirmed",
            CreatedAt = now.AddDays(-10),
            UpdatedAt = now.AddDays(-10)
        };
        var client = new User
        {
            Id = clientId,
            Name = "Cliente",
            Email = "client@virgo.test",
            Phone = "+525500000000",
            PasswordHash = "unused",
            Role = UserRole.Client,
            CreatedAt = now.AddYears(-1),
            UpdatedAt = now
        };
        var reviewRepository = new StubReviewRepository(new ReviewRecord("seed", "venue", venueId, clientId, client.Name, 5, "", booking.Id, now, null), ReviewCreateResult.Created);
        var handler = new CreateReviewHandler(
            reviewRepository,
            new StubBookingRepository(booking),
            new StubUserRepository(client),
            new FixedClock(now));

        var result = await handler.HandleAsync(clientId, venueId, booking.Id, 5, "Muy bien");

        Assert.Equal(CreateReviewFailure.None, result.Failure);
        Assert.Equal(clientId, result.Review!.AuthorId);
        Assert.Equal("Cliente", result.Review.AuthorName);
        Assert.Equal(booking.Id, result.Review.BookingId);
        Assert.Equal(now, result.Review.CreatedAt);

        var futureBooking = new Booking
        {
            Id = booking.Id, ClientId = booking.ClientId, IdempotencyKey = booking.IdempotencyKey, ClientName = booking.ClientName,
            VenueId = booking.VenueId, VenueName = booking.VenueName, Date = "2026-12-08", Hours = booking.Hours,
            Total = booking.Total, Deposit = booking.Deposit, Folio = booking.Folio, Status = booking.Status,
            CreatedAt = booking.CreatedAt, UpdatedAt = booking.UpdatedAt
        };
        var futureHandler = new CreateReviewHandler(reviewRepository, new StubBookingRepository(futureBooking), new StubUserRepository(client), new FixedClock(now));
        var future = await futureHandler.HandleAsync(clientId, venueId, futureBooking.Id, 5, "Muy bien");
        Assert.Equal(CreateReviewFailure.BookingNotEligible, future.Failure);

        var pendingBooking = new Booking
        {
            Id = booking.Id, ClientId = booking.ClientId, IdempotencyKey = booking.IdempotencyKey, ClientName = booking.ClientName,
            VenueId = booking.VenueId, VenueName = booking.VenueName, Date = booking.Date, Hours = booking.Hours,
            Total = booking.Total, Deposit = booking.Deposit, Folio = booking.Folio, Status = "pending_payment",
            CreatedAt = booking.CreatedAt, UpdatedAt = booking.UpdatedAt
        };
        var pendingHandler = new CreateReviewHandler(reviewRepository, new StubBookingRepository(pendingBooking), new StubUserRepository(client), new FixedClock(now));
        var pending = await pendingHandler.HandleAsync(clientId, venueId, pendingBooking.Id, 5, "Muy bien");
        Assert.Equal(CreateReviewFailure.BookingNotEligible, pending.Failure);
    }

    [Fact]
    public async Task ProviderCanReplyOnlyToAReviewForTheirOwnProviderProfile()
    {
        var now = new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);
        var providerId = Guid.NewGuid().ToString("D");
        var providerUserId = Guid.NewGuid().ToString("D");
        var review = new ReviewRecord(
            Guid.NewGuid().ToString("D"), "provider", providerId, Guid.NewGuid().ToString("D"),
            "Cliente", 5, "Excelente servicio", null, now.AddDays(-1), null);
        var repository = new StubReviewRepository(review);
        var handler = new ReplyReviewHandler(repository, new StubVenueRepository(), new StubProviderRepository(providerUserId, providerId), new FixedClock(now));

        var allowed = await handler.HandleAsync(review.Id, providerUserId, UserRole.Provider, "¡Gracias!");
        var wrongProvider = await handler.HandleAsync(review.Id, Guid.NewGuid().ToString("D"), UserRole.Provider, "Gracias");
        var wrongRole = await handler.HandleAsync(review.Id, providerUserId, UserRole.Owner, "Gracias");

        Assert.Equal(ReplyReviewFailure.None, allowed.Failure);
        Assert.Equal("¡Gracias!", allowed.Review!.Reply!.Text);
        Assert.Equal(now, allowed.Review.Reply.At);
        Assert.Equal(ReplyReviewFailure.NotAuthorized, wrongProvider.Failure);
        Assert.Equal(ReplyReviewFailure.NotAuthorized, wrongRole.Failure);
    }

    private sealed class FixedClock(DateTime now) : IClock
    {
        public DateTime UtcNow => now;
    }

    private sealed class StubReviewRepository(ReviewRecord seed, ReviewCreateResult createResult = ReviewCreateResult.VenueNotFound) : IReviewRepository
    {
        private ReviewRecord review = seed;

        public Task<IReadOnlyList<PublicReview>> ListAsync(string targetType, string targetId, PageRequest? page = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PublicReview>>([]);

        public Task<ReviewRecord?> FindByIdAsync(string reviewId, CancellationToken cancellationToken = default) =>
            Task.FromResult<ReviewRecord?>(review.Id == reviewId ? review : null);

        public Task<ReviewCreateResult> CreateVenueReviewAsync(ReviewRecord newReview, CancellationToken cancellationToken = default) =>
            Task.FromResult(createResult);

        public Task<ReviewRecord?> SetReplyAsync(string reviewId, string targetType, string targetId, ReviewReply reply, CancellationToken cancellationToken = default)
        {
            if (review.Id != reviewId || review.TargetType != targetType || review.TargetId != targetId) return Task.FromResult<ReviewRecord?>(null);
            review = review with { Reply = reply };
            return Task.FromResult<ReviewRecord?>(review);
        }

        public Task<ReviewRecord?> UpdateByAuthorAsync(string reviewId, string authorId, int stars, string text, CancellationToken cancellationToken = default) =>
            Task.FromResult<ReviewRecord?>(null);

        public Task<bool> DeleteByAuthorAsync(string reviewId, string authorId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }

    private sealed class StubBookingRepository(Booking booking) : IBookingRepository
    {
        public Task<IReadOnlyList<Booking>> ListVisibleAsync(string userId, IReadOnlyCollection<string> venueIds, PageRequest? page = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Booking>>([]);

        public Task<Booking?> FindVisibleAsync(string id, string userId, IReadOnlyCollection<string> venueIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<Booking?>(null);

        public Task<Booking?> FindByIdAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Booking?>(booking.Id == id ? booking : null);

        public Task<Booking?> FindByFolioVisibleAsync(string folio, string userId, IReadOnlyCollection<string> venueIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<Booking?>(null);

        public Task<Booking?> FindByIdempotencyKeyAsync(string clientId, string idempotencyKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<Booking?>(null);

        public Task<string> NextFolioAsync(int year, CancellationToken cancellationToken = default) => Task.FromResult(string.Empty);

        public Task AddAsync(Booking newBooking, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class StubUserRepository(User user) : IUserRepository
    {
        public Task<User?> FindByEmailAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult<User?>(null);
        public Task<User?> FindByIdAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult<User?>(user.Id == id ? user : null);
        public Task AddAsync(User newUser, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(User updatedUser, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<User?> RecordFailedLoginAsync(string userId, DateTime now, int lockoutThreshold, TimeSpan lockoutDuration, CancellationToken cancellationToken = default) => Task.FromResult<User?>(null);
        public Task ResetLoginFailuresAsync(string userId, DateTime now, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SetPasswordAsync(string userId, string passwordHash, DateTime now, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task SetProviderIdAsync(string userId, string providerId, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> SetVerifiedAsync(string userId, DateTime now, CancellationToken cancellationToken = default) => Task.FromResult(false);

        public Task<User?> UpdateProfileAsync(string userId, string name, string phone, DateTime now, CancellationToken cancellationToken = default) => Task.FromResult<User?>(null);

        public Task SetMfaEnabledAsync(string userId, bool enabled, DateTime now, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class StubProviderRepository(string ownerId, string providerId) : IProviderRepository
    {
        private readonly Provider provider = new()
        {
            Id = providerId,
            UserId = ownerId,
            BusinessName = "Proveedor de prueba",
            Category = "Música",
            Description = "Servicio para eventos.",
            Pricing = "per_event",
            ResponseTime = "Menos de 24 h",
            Zones = [],
            Packages = [],
            Gallery = [],
            Status = "published",
            CreatedAt = DateTime.UnixEpoch,
            UpdatedAt = DateTime.UnixEpoch
        };

        public Task<IReadOnlyList<Provider>> ListPublishedAsync(ProviderFilter filter, PageRequest? page = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Provider>>([]);

        public Task<Provider?> FindPublishedAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Provider?>(provider.Id == id ? provider : null);

        public Task<Provider?> FindByUserAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Provider?>(provider.UserId == userId ? provider : null);

        public Task<bool> CreateAsync(Provider newProvider, CancellationToken cancellationToken = default) => Task.FromResult(false);

        public Task UpdateAsync(Provider updatedProvider, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class StubVenueRepository : IVenueRepository
    {
        public Task<IReadOnlyList<Venue>> ListPublishedAsync(string? zone, string? category, PageRequest? page = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Venue>>([]);

        public Task<IReadOnlyList<NearbyVenue>> ListNearbyAsync(GeoQuery near, string? zone, string? category, PageRequest? page = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<NearbyVenue>>([]);

        public Task<IReadOnlyList<Venue>> ListOwnedAsync(string ownerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Venue>>([]);

        public Task<Venue?> FindPublishedAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult<Venue?>(null);

        public Task<Venue> CreateAsync(CreateVenueCommand command, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<Venue?> UpdateAsync(PatchVenueCommand command, CancellationToken cancellationToken = default) => Task.FromResult<Venue?>(null);

        public Task<Venue?> PublishAsync(string venueId, string ownerId, CancellationToken cancellationToken = default) => Task.FromResult<Venue?>(null);
    }
}
