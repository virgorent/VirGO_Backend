using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VirGo.Application.Abstractions;
using VirGo.Application.Ai;

namespace VirGo.Infrastructure.Ai;

/// <summary>
/// Contadores diarios en la caché distribuida (Redis en producción): por persona y global (spec 906, RF-03 y RF-04).
/// Lectura y escritura no atómicas: con el tráfico del curso, una petición de más en una carrera es aceptable.
/// Si Redis falla se deja pasar: el proveedor gratuito no cobra y tiene su propio límite.
/// </summary>
public sealed partial class DistributedAiUsageLimiter(
    IDistributedCache cache,
    IClock clock,
    IOptions<AssistantOptions> options,
    ILogger<DistributedAiUsageLimiter> logger) : IAiUsageLimiter
{
    public async Task<AiUsageDecision> TryConsumeAsync(string userId, CancellationToken cancellationToken = default)
    {
        var day = clock.UtcNow.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        var userKey = $"ai:usage:user:{Hash(userId)}:{day}";
        var globalKey = $"ai:usage:global:{day}";
        try
        {
            var user = await ReadAsync(userKey, cancellationToken);
            if (user >= options.Value.DailyLimitPerUser) return AiUsageDecision.UserLimitReached;
            var global = await ReadAsync(globalKey, cancellationToken);
            if (global >= options.Value.GlobalDailyLimit) return AiUsageDecision.GlobalLimitReached;

            var expiry = new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(26) };
            await cache.SetStringAsync(userKey, (user + 1).ToString(CultureInfo.InvariantCulture), expiry, cancellationToken);
            await cache.SetStringAsync(globalKey, (global + 1).ToString(CultureInfo.InvariantCulture), expiry, cancellationToken);
            return AiUsageDecision.Allowed;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            LogCounterFailure(logger, exception.GetType().Name);
            return AiUsageDecision.Allowed;
        }
    }

    private async Task<int> ReadAsync(string key, CancellationToken cancellationToken) =>
        int.TryParse(await cache.GetStringAsync(key, cancellationToken), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;

    // El id del usuario no aparece en la llave.
    private static string Hash(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..32];

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudo leer el contador de IA ({Error}); se permite la petición.")]
    private static partial void LogCounterFailure(ILogger logger, string error);
}
