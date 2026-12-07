using System.Globalization;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Application.Marketplace;
using VirGo.Domain.Auth;
using VirGo.Domain.Providers;

namespace VirGo.Application.Providers;

public enum CreateReviewFailure
{
    None,
    UserNotFound,
    BookingNotFound,
    BookingNotOwned,
    BookingVenueMismatch,
    BookingNotEligible,
    VenueNotFound,
    Duplicate
}

public sealed record CreateReviewOutcome(ReviewRecord? Review, CreateReviewFailure Failure);

public sealed class CreateReviewHandler(
    IReviewRepository reviews,
    IBookingRepository bookings,
    IUserRepository users,
    IClock clock)
{
    public async Task<CreateReviewOutcome> HandleAsync(
        string authorId,
        string venueId,
        string bookingId,
        int stars,
        string text,
        CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(authorId, cancellationToken);
        if (user is null) return new(null, CreateReviewFailure.UserNotFound);

        var booking = await bookings.FindByIdAsync(bookingId, cancellationToken);
        if (booking is null) return new(null, CreateReviewFailure.BookingNotFound);
        if (!string.Equals(booking.ClientId, authorId, StringComparison.Ordinal)) return new(null, CreateReviewFailure.BookingNotOwned);
        if (!string.Equals(booking.VenueId, venueId, StringComparison.Ordinal)) return new(null, CreateReviewFailure.BookingVenueMismatch);

        if (!DateOnly.TryParseExact(booking.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var eventDate)
            || !string.Equals(booking.Status, "confirmed", StringComparison.Ordinal)
            || eventDate >= DateOnly.FromDateTime(clock.UtcNow))
        {
            return new(null, CreateReviewFailure.BookingNotEligible);
        }

        var review = new ReviewRecord(
            Guid.NewGuid().ToString("D"),
            "venue",
            venueId,
            authorId,
            user.Name,
            stars,
            text,
            bookingId,
            clock.UtcNow,
            null);
        var result = await reviews.CreateVenueReviewAsync(review, cancellationToken);
        return result switch
        {
            ReviewCreateResult.Created => new(review, CreateReviewFailure.None),
            ReviewCreateResult.Duplicate => new(null, CreateReviewFailure.Duplicate),
            _ => new(null, CreateReviewFailure.VenueNotFound)
        };
    }
}

public enum ReplyReviewFailure
{
    None,
    NotFound,
    NotAuthorized
}

public sealed record ReplyReviewOutcome(ReviewRecord? Review, ReplyReviewFailure Failure);

public sealed class ReplyReviewHandler(
    IReviewRepository reviews,
    IVenueRepository venues,
    IProviderRepository providers,
    IClock clock)
{
    public async Task<ReplyReviewOutcome> HandleAsync(
        string reviewId,
        string actorId,
        UserRole actorRole,
        string text,
        CancellationToken cancellationToken = default)
    {
        var review = await reviews.FindByIdAsync(reviewId, cancellationToken);
        if (review is null) return new(null, ReplyReviewFailure.NotFound);

        var ownsTarget = review.TargetType switch
        {
            "venue" when actorRole == UserRole.Owner =>
                (await venues.ListOwnedAsync(actorId, cancellationToken)).Any(venue => venue.Id == review.TargetId),
            "provider" when actorRole == UserRole.Provider =>
                (await providers.FindByUserAsync(actorId, cancellationToken))?.Id == review.TargetId,
            _ => false
        };
        if (!ownsTarget) return new(null, ReplyReviewFailure.NotAuthorized);

        var updated = await reviews.SetReplyAsync(
            review.Id,
            review.TargetType,
            review.TargetId,
            new ReviewReply(text, clock.UtcNow),
            cancellationToken);
        return updated is null
            ? new(null, ReplyReviewFailure.NotFound)
            : new(updated, ReplyReviewFailure.None);
    }
}
