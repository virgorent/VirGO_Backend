using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;
using VirGo.Application.Abstractions;
using VirGo.Application.Contact;

namespace VirGo.Infrastructure.Contact;

public sealed class InMemoryContactRepository : IContactRepository
{
    private readonly List<ContactMessage> messages = [];

    public IReadOnlyList<ContactMessage> Messages
    {
        get
        {
            lock (messages) return messages.ToArray();
        }
    }

    public Task AddAsync(ContactMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (messages) messages.Add(message);
        return Task.CompletedTask;
    }
}

public sealed class MongoContactRepository(IMongoDatabase database) : IContactRepository
{
    private readonly IMongoCollection<BsonDocument> messages = database.GetCollection<BsonDocument>("contactMessages");

    public Task AddAsync(ContactMessage message, CancellationToken cancellationToken = default)
    {
        var document = new BsonDocument
        {
            ["_id"] = message.Id,
            ["name"] = message.Name,
            ["email"] = message.Email,
            ["message"] = message.Message,
            ["createdAt"] = new BsonDateTime(message.CreatedAt)
        };
        if (message.UserId is not null) document["userId"] = message.UserId;
        return messages.InsertOneAsync(document, cancellationToken: cancellationToken);
    }
}

/// <summary>
/// Contadores por hora en la caché distribuida: 5 envíos por IP y 3 por correo (spec 096, RF-02).
/// Llaves con hash: ni la IP ni el correo quedan legibles en Redis. Si Redis falla, deja pasar.
/// </summary>
public sealed partial class DistributedContactRateLimiter(IDistributedCache cache, IClock clock, ILogger<DistributedContactRateLimiter> logger) : IContactRateLimiter
{
    public const int PerIpPerHour = 5;
    public const int PerEmailPerHour = 3;

    public async Task<bool> TryConsumeAsync(string clientIp, string email, CancellationToken cancellationToken = default)
    {
        var hour = clock.UtcNow.ToString("yyyyMMddHH", CultureInfo.InvariantCulture);
        var ipKey = $"contact:ip:{Hash(clientIp)}:{hour}";
        var emailKey = $"contact:email:{Hash(email)}:{hour}";
        try
        {
            var ip = await ReadAsync(ipKey, cancellationToken);
            var byEmail = await ReadAsync(emailKey, cancellationToken);
            if (ip >= PerIpPerHour || byEmail >= PerEmailPerHour) return false;

            var expiry = new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(2) };
            await cache.SetStringAsync(ipKey, (ip + 1).ToString(CultureInfo.InvariantCulture), expiry, cancellationToken);
            await cache.SetStringAsync(emailKey, (byEmail + 1).ToString(CultureInfo.InvariantCulture), expiry, cancellationToken);
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            LogCounterFailure(logger, exception.GetType().Name);
            return true;
        }
    }

    private async Task<int> ReadAsync(string key, CancellationToken cancellationToken) =>
        int.TryParse(await cache.GetStringAsync(key, cancellationToken), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;

    private static string Hash(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..32];

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudo leer el contador de contacto ({Error}); se permite el envío.")]
    private static partial void LogCounterFailure(ILogger logger, string error);
}
