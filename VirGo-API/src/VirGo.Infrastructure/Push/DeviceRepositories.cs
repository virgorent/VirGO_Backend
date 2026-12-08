using MongoDB.Bson;
using MongoDB.Driver;
using VirGo.Application.Push;

namespace VirGo.Infrastructure.Push;

public sealed class InMemoryDeviceRepository : IDeviceRepository
{
    private readonly List<Device> devices = [];
    private readonly Lock gate = new();

    public Task<Device> RegisterAsync(string userId, string token, string platform, string? appVersion, DateTime now, int maxPerUser, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            var current = devices.FirstOrDefault(device => device.Token == token);
            var saved = current is null
                ? new Device(Guid.NewGuid().ToString("D"), userId, token, platform, appVersion, now, now)
                : current with { UserId = userId, Platform = platform, AppVersion = appVersion, UpdatedAt = now };
            if (current is not null) devices.Remove(current);
            devices.Add(saved);

            var extra = devices.Where(device => device.UserId == userId).OrderByDescending(device => device.UpdatedAt).Skip(maxPerUser).ToArray();
            foreach (var device in extra) devices.Remove(device);
            return Task.FromResult(saved);
        }
    }

    public Task DeleteAsync(string userId, string deviceId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate) devices.RemoveAll(device => device.Id == deviceId && device.UserId == userId);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Device>> ListForUserAsync(string userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate) return Task.FromResult<IReadOnlyList<Device>>(devices.Where(device => device.UserId == userId).ToArray());
    }

    public Task DeleteByTokenAsync(string token, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate) devices.RemoveAll(device => device.Token == token);
        return Task.CompletedTask;
    }

    // Borrado definitivo (spec 018).
    internal void RemoveForUser(string userId)
    {
        lock (gate) devices.RemoveAll(device => device.UserId == userId);
    }
}

/// <summary>Colección <c>devices</c> (índice único por token). Mismas reglas que la versión en memoria.</summary>
public sealed class MongoDeviceRepository(IMongoDatabase database) : IDeviceRepository
{
    private static readonly FilterDefinitionBuilder<BsonDocument> Filter = Builders<BsonDocument>.Filter;
    private readonly IMongoCollection<BsonDocument> devices = database.GetCollection<BsonDocument>("devices");

    public async Task<Device> RegisterAsync(string userId, string token, string platform, string? appVersion, DateTime now, int maxPerUser, CancellationToken cancellationToken = default)
    {
        var update = Builders<BsonDocument>.Update
            .Set("userId", userId)
            .Set("platform", platform)
            .Set("updatedAt", new BsonDateTime(now))
            .SetOnInsert("_id", Guid.NewGuid().ToString("D"))
            .SetOnInsert("createdAt", new BsonDateTime(now));
        update = appVersion is null ? update.Unset("appVersion") : update.Set("appVersion", appVersion);

        BsonDocument document;
        try
        {
            document = await Upsert(token, update, cancellationToken);
        }
        catch (MongoCommandException exception) when (exception.Code == 11000)
        {
            // Dos registros simultáneos del mismo token: el segundo encuentra el documento y lo actualiza.
            document = await Upsert(token, update, cancellationToken);
        }

        var stale = await devices.Find(Filter.Eq("userId", userId))
            .Sort(Builders<BsonDocument>.Sort.Descending("updatedAt"))
            .Skip(maxPerUser)
            .Project(Builders<BsonDocument>.Projection.Include("_id"))
            .ToListAsync(cancellationToken);
        if (stale.Count > 0)
        {
            await devices.DeleteManyAsync(Filter.In("_id", stale.Select(item => item["_id"])), cancellationToken);
        }

        return Map(document);
    }

    public Task DeleteAsync(string userId, string deviceId, CancellationToken cancellationToken = default) =>
        devices.DeleteOneAsync(Filter.And(Filter.Eq("_id", deviceId), Filter.Eq("userId", userId)), cancellationToken);

    public async Task<IReadOnlyList<Device>> ListForUserAsync(string userId, CancellationToken cancellationToken = default) =>
        (await devices.Find(Filter.Eq("userId", userId)).Limit(20).ToListAsync(cancellationToken)).Select(Map).ToArray();

    public Task DeleteByTokenAsync(string token, CancellationToken cancellationToken = default) =>
        devices.DeleteOneAsync(Filter.Eq("token", token), cancellationToken);

    private Task<BsonDocument> Upsert(string token, UpdateDefinition<BsonDocument> update, CancellationToken cancellationToken) =>
        devices.FindOneAndUpdateAsync(
            Filter.Eq("token", token),
            update,
            new FindOneAndUpdateOptions<BsonDocument> { IsUpsert = true, ReturnDocument = ReturnDocument.After },
            cancellationToken);

    private static Device Map(BsonDocument document) => new(
        document["_id"].AsString,
        document["userId"].AsString,
        document["token"].AsString,
        document["platform"].AsString,
        document.TryGetValue("appVersion", out var version) && version.IsString ? version.AsString : null,
        document["createdAt"].ToUniversalTime(),
        document["updatedAt"].ToUniversalTime());
}
