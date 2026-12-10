using MongoDB.Bson;
using MongoDB.Driver;
using VirGo.Application.Auth;

namespace VirGo.Infrastructure.Auth;

/// <summary>Retos de verificación en dos pasos en memoria (desarrollo y pruebas). Spec 113.</summary>
public sealed class InMemoryMfaChallengeRepository : IMfaChallengeRepository
{
    private readonly object sync = new();
    private readonly Dictionary<string, MfaChallenge> challenges = new(StringComparer.Ordinal);

    internal void RemoveForUser(string userId)
    {
        lock (sync)
        {
            foreach (var key in challenges.Where(pair => pair.Value.UserId == userId).Select(pair => pair.Key).ToArray()) challenges.Remove(key);
        }
    }

    public Task ReplaceAsync(MfaChallenge challenge, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync)
        {
            foreach (var key in challenges
                .Where(pair => pair.Value.UserId == challenge.UserId && pair.Value.Purpose == challenge.Purpose)
                .Select(pair => pair.Key)
                .ToArray())
            {
                challenges.Remove(key);
            }
            challenges[challenge.Id] = challenge;
        }
        return Task.CompletedTask;
    }

    public Task<MfaChallenge?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync) return Task.FromResult(challenges.Values.FirstOrDefault(challenge => challenge.TokenHash == tokenHash));
    }

    public Task<MfaChallenge?> FindAsync(string userId, string purpose, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync) return Task.FromResult(challenges.Values.FirstOrDefault(challenge => challenge.UserId == userId && challenge.Purpose == purpose));
    }

    public Task<int?> IncrementAttemptsAsync(string id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync)
        {
            if (!challenges.TryGetValue(id, out var challenge)) return Task.FromResult<int?>(null);
            var updated = challenge with { Attempts = challenge.Attempts + 1 };
            challenges[id] = updated;
            return Task.FromResult<int?>(updated.Attempts);
        }
    }

    public Task<bool> TryRenewCodeAsync(
        string id,
        string codeHash,
        DateTime sentAt,
        DateTime expiresAt,
        int maxResends,
        DateTime sentNoLaterThan,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync)
        {
            if (!challenges.TryGetValue(id, out var challenge)
                || challenge.Resends >= maxResends
                || challenge.LastSentAt > sentNoLaterThan)
            {
                return Task.FromResult(false);
            }

            challenges[id] = challenge with
            {
                CodeHash = codeHash,
                Resends = challenge.Resends + 1,
                LastSentAt = sentAt,
                ExpiresAt = expiresAt
            };
            return Task.FromResult(true);
        }
    }

    public Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (sync) return Task.FromResult(challenges.Remove(id));
    }
}

/// <summary>Retos de verificación en dos pasos en la colección <c>mfaChallenges</c>. Spec 113.</summary>
public sealed class MongoMfaChallengeRepository(IMongoDatabase database) : IMfaChallengeRepository
{
    private static readonly FilterDefinitionBuilder<BsonDocument> Filter = Builders<BsonDocument>.Filter;
    private readonly IMongoCollection<BsonDocument> challenges = database.GetCollection<BsonDocument>("mfaChallenges");

    public async Task ReplaceAsync(MfaChallenge challenge, CancellationToken cancellationToken = default)
    {
        await challenges.DeleteManyAsync(
            Filter.And(Filter.Eq("userId", challenge.UserId), Filter.Eq("purpose", challenge.Purpose)),
            cancellationToken);
        await challenges.InsertOneAsync(new BsonDocument
        {
            ["_id"] = challenge.Id,
            ["userId"] = challenge.UserId,
            ["purpose"] = challenge.Purpose,
            ["tokenHash"] = challenge.TokenHash,
            ["codeHash"] = challenge.CodeHash,
            ["attempts"] = challenge.Attempts,
            ["resends"] = challenge.Resends,
            ["lastSentAt"] = new BsonDateTime(challenge.LastSentAt),
            ["expiresAt"] = new BsonDateTime(challenge.ExpiresAt),
            ["createdAt"] = new BsonDateTime(challenge.CreatedAt)
        }, cancellationToken: cancellationToken);
    }

    public async Task<MfaChallenge?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default)
    {
        var document = await challenges.Find(Filter.Eq("tokenHash", tokenHash)).FirstOrDefaultAsync(cancellationToken);
        return document is null ? null : Map(document);
    }

    public async Task<MfaChallenge?> FindAsync(string userId, string purpose, CancellationToken cancellationToken = default)
    {
        var document = await challenges
            .Find(Filter.And(Filter.Eq("userId", userId), Filter.Eq("purpose", purpose)))
            .FirstOrDefaultAsync(cancellationToken);
        return document is null ? null : Map(document);
    }

    public async Task<int?> IncrementAttemptsAsync(string id, CancellationToken cancellationToken = default)
    {
        // El validador limita attempts a 5: no se incrementa más allá.
        var document = await challenges.FindOneAndUpdateAsync(
            Filter.And(Filter.Eq("_id", id), Filter.Lt("attempts", MfaHandler.MaxAttempts)),
            Builders<BsonDocument>.Update.Inc("attempts", 1),
            new FindOneAndUpdateOptions<BsonDocument> { ReturnDocument = ReturnDocument.After },
            cancellationToken);
        if (document is not null) return document["attempts"].AsInt32;

        var current = await challenges.Find(Filter.Eq("_id", id)).FirstOrDefaultAsync(cancellationToken);
        return current?["attempts"].AsInt32;
    }

    public async Task<bool> TryRenewCodeAsync(
        string id,
        string codeHash,
        DateTime sentAt,
        DateTime expiresAt,
        int maxResends,
        DateTime sentNoLaterThan,
        CancellationToken cancellationToken = default)
    {
        var result = await challenges.UpdateOneAsync(
            Filter.And(
                Filter.Eq("_id", id),
                Filter.Lt("resends", maxResends),
                Filter.Lte("lastSentAt", new BsonDateTime(sentNoLaterThan))),
            Builders<BsonDocument>.Update
                .Set("codeHash", codeHash)
                .Inc("resends", 1)
                .Set("lastSentAt", new BsonDateTime(sentAt))
                .Set("expiresAt", new BsonDateTime(expiresAt)),
            cancellationToken: cancellationToken);
        return result.ModifiedCount == 1;
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var result = await challenges.DeleteOneAsync(Filter.Eq("_id", id), cancellationToken);
        return result.DeletedCount == 1;
    }

    private static MfaChallenge Map(BsonDocument document) => new(
        document["_id"].AsString,
        document["userId"].AsString,
        document["purpose"].AsString,
        document["tokenHash"].AsString,
        document["codeHash"].AsString,
        document["attempts"].AsInt32,
        document["resends"].AsInt32,
        document["lastSentAt"].ToUniversalTime(),
        document["expiresAt"].ToUniversalTime(),
        document["createdAt"].ToUniversalTime());
}
