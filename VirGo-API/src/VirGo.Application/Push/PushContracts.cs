using Microsoft.Extensions.Logging;
using VirGo.Application.Jobs;

namespace VirGo.Application.Push;

/// <summary>Teléfono registrado para push (spec 105). El token de FCM solo lo ve su dueño.</summary>
public sealed record Device(string Id, string UserId, string Token, string Platform, string? AppVersion, DateTime CreatedAt, DateTime UpdatedAt);

public interface IDeviceRepository
{
    /// <summary>
    /// Registra o actualiza el token (RF-01, RF-03). Si el token era de otra cuenta, se reasigna (RF-04).
    /// Conserva como máximo <paramref name="maxPerUser"/> dispositivos por persona, quitando los más viejos.
    /// </summary>
    Task<Device> RegisterAsync(string userId, string token, string platform, string? appVersion, DateTime now, int maxPerUser, CancellationToken cancellationToken = default);

    /// <summary>Borra el dispositivo solo si es de <paramref name="userId"/> (RF-02).</summary>
    Task DeleteAsync(string userId, string deviceId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Device>> ListForUserAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Quita un token que FCM rechazó (RF-05).</summary>
    Task DeleteByTokenAsync(string token, CancellationToken cancellationToken = default);
}

/// <summary>Contenido de la notificación: título y cuerpo genéricos, sin datos personales; <c>Type</c> e <c>Id</c> van en data.</summary>
public sealed record PushMessage(string Title, string Body, string Type, string Id);

public enum PushResult
{
    Sent,
    InvalidToken,
    Failed,
    Disabled
}

public interface IPushSender
{
    Task<PushResult> SendAsync(string token, PushMessage message, CancellationToken cancellationToken = default);
}

/// <summary>Textos de cada evento (sección 5 del spec 105). Visibles en la pantalla de bloqueo: nunca llevan nombres ni montos.</summary>
public static class PushMessages
{
    public static PushMessage QuoteCreated(string quoteId) =>
        new("Nueva solicitud de cotización", "Tienes una nueva solicitud. Ábrela en VirGo.", "quote", quoteId);

    public static PushMessage QuoteAnswered(string quoteId) =>
        new("Cotización respondida", "Respondieron tu solicitud de cotización.", "quote", quoteId);

    public static PushMessage BookingCreated(string bookingId) =>
        new("Reserva creada", "Se registró una reserva. Revisa los detalles en VirGo.", "booking", bookingId);

    public static PushMessage BookingConfirmed(string bookingId) =>
        new("Reserva confirmada", "Tu reservación fue confirmada. Ábrela para ver los detalles.", "booking", bookingId);

    public static PushMessage BookingCancelled(string bookingId) =>
        new("Reserva cancelada", "Tu reservación fue cancelada. Ábrela para ver los detalles.", "booking", bookingId);

    public static PushMessage MessageCreated(string conversationId) =>
        new("Nuevo mensaje", "Tienes un mensaje nuevo en VirGo.", "message", conversationId);
}

public sealed record PushDelivery(int Sent, int Failed, int Removed);

/// <summary>Envía un mensaje a todos los teléfonos de una persona. Nunca lanza por fallas del proveedor.</summary>
public sealed partial class PushDispatcher(IDeviceRepository devices, IPushSender sender, ILogger<PushDispatcher> logger)
{
    public async Task<PushDelivery> SendToUserAsync(string userId, PushMessage message, CancellationToken cancellationToken = default)
    {
        var sent = 0;
        var failed = 0;
        var removed = 0;
        foreach (var device in await devices.ListForUserAsync(userId, cancellationToken))
        {
            PushResult result;
            try
            {
                result = await sender.SendAsync(device.Token, message, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                LogSendException(logger, exception.GetType().Name, message.Type);
                result = PushResult.Failed;
            }

            switch (result)
            {
                case PushResult.Sent:
                    sent++;
                    break;
                case PushResult.InvalidToken:
                    await devices.DeleteByTokenAsync(device.Token, cancellationToken);
                    removed++;
                    break;
                case PushResult.Failed:
                    failed++;
                    break;
            }
        }

        return new PushDelivery(sent, failed, removed);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Falló el envío push {Type} ({Error}).")]
    private static partial void LogSendException(ILogger logger, string error, string type);
}

/// <summary>Trabajo <c>push.send</c>: solo lleva el destinatario y el contenido genérico.</summary>
public static class PushJobs
{
    public static JobMessage Create(string userId, PushMessage message, string? correlationId = null) =>
        new(JobTypes.PushSend, new Dictionary<string, string>
        {
            ["userId"] = userId,
            ["title"] = message.Title,
            ["body"] = message.Body,
            ["pushType"] = message.Type,
            ["id"] = message.Id
        }, correlationId);
}

public sealed class PushDeliveryException(string message) : Exception(message);

/// <summary>
/// Entrega asíncrona (RF-09). Si todos los teléfonos fallaron por un error temporal, lanza para que la cola reintente
/// y, al agotar los intentos, lo mande a la DLQ (RF-11). Sin teléfonos registrados no hay nada que hacer.
/// </summary>
public sealed class PushSendHandler(PushDispatcher dispatcher) : IJobHandler
{
    public string Type => JobTypes.PushSend;

    public async Task HandleAsync(JobMessage message, CancellationToken cancellationToken = default)
    {
        var push = new PushMessage(message.Get("title"), message.Get("body"), message.Get("pushType"), message.Get("id"));
        var delivery = await dispatcher.SendToUserAsync(message.Get("userId"), push, cancellationToken);
        if (delivery.Sent == 0 && delivery.Failed > 0)
        {
            throw new PushDeliveryException("No se pudo entregar la notificación; se reintentará.");
        }
    }
}
