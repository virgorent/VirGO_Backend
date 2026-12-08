using VirGo.Application.Abstractions;
using VirGo.Application.Push;
using VirGo.Domain.Notifications;

namespace VirGo.Application.Jobs;

/// <summary>
/// <c>quote.created</c> (spec 105, RF-07): aviso dentro de la app y push al dueño del salón.
/// Idempotente: el id del aviso sale del id de la cotización.
/// </summary>
public sealed class QuoteCreatedHandler(INoticeRepository notices, PushDispatcher push, IClock clock) : IJobHandler
{
    public string Type => JobTypes.QuoteCreated;

    public async Task HandleAsync(JobMessage message, CancellationToken cancellationToken = default)
    {
        var quoteId = message.Get("quoteId");
        var ownerId = message.Get("ownerId");
        var content = PushMessages.QuoteCreated(quoteId);
        await QuoteNotices.AddAsync(notices, clock, DeterministicNoticeIds.ForQuoteCreated(quoteId), ownerId, content, quoteId, cancellationToken);
        await push.SendToUserAsync(ownerId, content, cancellationToken);
    }
}

/// <summary><c>quote.answered</c> (RF-06): aviso dentro de la app y push al cliente.</summary>
public sealed class QuoteAnsweredHandler(INoticeRepository notices, PushDispatcher push, IClock clock) : IJobHandler
{
    public string Type => JobTypes.QuoteAnswered;

    public async Task HandleAsync(JobMessage message, CancellationToken cancellationToken = default)
    {
        var quoteId = message.Get("quoteId");
        var clientId = message.Get("clientId");
        var content = PushMessages.QuoteAnswered(quoteId);
        await QuoteNotices.AddAsync(notices, clock, DeterministicNoticeIds.ForQuoteAnswered(quoteId), clientId, content, quoteId, cancellationToken);
        await push.SendToUserAsync(clientId, content, cancellationToken);
    }
}

/// <summary>
/// <c>booking.confirmed</c> / <c>booking.cancelled</c> (RF-14): el dueño cambió el estado; aviso y push al cliente.
/// Idempotente por reserva y estado.
/// </summary>
public abstract class BookingStatusHandler(INoticeRepository notices, PushDispatcher push, IClock clock, string type, string status, string kind) : IJobHandler
{
    private static readonly TimeSpan Retention = TimeSpan.FromDays(90);

    public string Type => type;

    protected abstract PushMessage Content(string bookingId);

    public async Task HandleAsync(JobMessage message, CancellationToken cancellationToken = default)
    {
        var bookingId = message.Get("bookingId");
        var clientId = message.Get("clientId");
        var content = Content(bookingId);
        var now = clock.UtcNow;
        await notices.AddIfAbsentAsync(new Notice
        {
            Id = DeterministicNoticeIds.ForBookingStatus(bookingId, status).ToString("D"),
            UserId = clientId,
            Kind = kind,
            Title = content.Title,
            Body = content.Body,
            Link = $"/bookings/{bookingId}",
            Read = false,
            CreatedAt = now,
            PurgeAt = now.Add(Retention)
        }, cancellationToken);
        await push.SendToUserAsync(clientId, content, cancellationToken);
    }
}

public sealed class BookingConfirmedHandler(INoticeRepository notices, PushDispatcher push, IClock clock)
    : BookingStatusHandler(notices, push, clock, JobTypes.BookingConfirmed, "confirmed", "booking")
{
    protected override PushMessage Content(string bookingId) => PushMessages.BookingConfirmed(bookingId);
}

public sealed class BookingCancelledHandler(INoticeRepository notices, PushDispatcher push, IClock clock)
    : BookingStatusHandler(notices, push, clock, JobTypes.BookingCancelled, "cancelled", "cancellation")
{
    protected override PushMessage Content(string bookingId) => PushMessages.BookingCancelled(bookingId);
}

internal static class QuoteNotices
{
    private static readonly TimeSpan Retention = TimeSpan.FromDays(90);

    public static Task AddAsync(INoticeRepository notices, IClock clock, Guid id, string userId, PushMessage content, string quoteId, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        return notices.AddIfAbsentAsync(new Notice
        {
            Id = id.ToString("D"),
            UserId = userId,
            Kind = "quote",
            Title = content.Title,
            Body = content.Body,
            Link = $"/quotes/{quoteId}",
            Read = false,
            CreatedAt = now,
            PurgeAt = now.Add(Retention)
        }, cancellationToken);
    }
}
