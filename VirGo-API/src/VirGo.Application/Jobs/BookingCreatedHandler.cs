using VirGo.Application.Abstractions;
using VirGo.Application.Push;
using VirGo.Domain.Notifications;

namespace VirGo.Application.Jobs;

/// <summary>Creates the in-app notice for a new booking. Idempotent: the notice id derives from the booking id.</summary>
public sealed class BookingCreatedHandler(INoticeRepository notices, PushDispatcher push, IClock clock) : IJobHandler
{
    private static readonly TimeSpan Retention = TimeSpan.FromDays(90);

    public string Type => JobTypes.BookingCreated;

    public async Task HandleAsync(JobMessage message, CancellationToken cancellationToken = default)
    {
        var bookingId = message.Get("bookingId");
        var now = clock.UtcNow;
        var notice = new Notice
        {
            Id = DeterministicNoticeIds.ForBookingCreated(bookingId).ToString("D"),
            UserId = message.Get("clientId"),
            Kind = "booking",
            Title = "Reservación registrada",
            Body = $"Tu reservación {message.Get("folio")} para el {message.Get("date")} quedó registrada y está pendiente de pago.",
            Link = $"/bookings/{bookingId}",
            Read = false,
            CreatedAt = now,
            PurgeAt = now.Add(Retention)
        };

        await notices.AddIfAbsentAsync(notice, cancellationToken);

        // RF-08: push al cliente y al dueño del salón, una vez por destinatario. Sin dueño en mensajes antiguos, solo al cliente.
        var content = PushMessages.BookingCreated(bookingId);
        var recipients = new[] { message.Get("clientId"), message.Data?.GetValueOrDefault("ownerId") }
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal);
        foreach (var recipient in recipients)
        {
            await push.SendToUserAsync(recipient!, content, cancellationToken);
        }
    }
}
