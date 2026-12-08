using MongoDB.Bson;
using MongoDB.Driver;
using VirGo.Application.Common;
using VirGo.Application.Marketplace;
using VirGo.Domain.Marketplace;

namespace VirGo.Infrastructure;

public sealed class InMemoryFavoriteRepository : IFavoriteRepository
{
    private readonly List<Favorite> favorites = [];
    private readonly object gate = new();

    internal void RemoveForUserOrTargets(string userId, IReadOnlyCollection<string> targetIds)
    {
        lock (gate) favorites.RemoveAll(favorite => favorite.UserId == userId || targetIds.Contains(favorite.TargetId, StringComparer.Ordinal));
    }

    internal void RemoveVenue(string venueId)
    {
        lock (gate) favorites.RemoveAll(favorite => favorite.TargetType == "venue" && favorite.TargetId == venueId);
    }

    public Task<IReadOnlyList<Favorite>> ListAsync(string userId, PageRequest page, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            IReadOnlyList<Favorite> result = favorites
                .Where(favorite => favorite.UserId == userId)
                .OrderByDescending(favorite => favorite.CreatedAt)
                .ThenBy(favorite => favorite.Id, StringComparer.Ordinal)
                .Skip(page.Skip)
                .Take(page.Fetch)
                .ToArray();
            return Task.FromResult(result);
        }
    }

    public Task<Favorite?> AddAsync(Favorite favorite, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(favorite);
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (favorites.Any(item => item.UserId == favorite.UserId && item.TargetType == favorite.TargetType && item.TargetId == favorite.TargetId))
            {
                return Task.FromResult<Favorite?>(null);
            }

            favorites.Add(favorite);
            return Task.FromResult<Favorite?>(favorite);
        }
    }

    public Task<bool> DeleteAsync(string userId, string targetType, string targetId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            return Task.FromResult(favorites.RemoveAll(favorite =>
                favorite.UserId == userId && favorite.TargetType == targetType && favorite.TargetId == targetId) > 0);
        }
    }
}

public sealed class MongoFavoriteRepository(IMongoDatabase database) : IFavoriteRepository
{
    private readonly IMongoCollection<BsonDocument> favorites = database.GetCollection<BsonDocument>("favorites");

    public async Task<IReadOnlyList<Favorite>> ListAsync(string userId, PageRequest page, CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.Eq("userId", userId);
        var sort = Builders<BsonDocument>.Sort.Combine(
            Builders<BsonDocument>.Sort.Descending("createdAt"),
            Builders<BsonDocument>.Sort.Ascending("_id"));
        var documents = await favorites.Find(filter)
            .Sort(sort)
            .Skip(page.Skip)
            .Limit(page.Fetch)
            .ToListAsync(cancellationToken);
        return documents.Select(Map).ToArray();
    }

    public async Task<Favorite?> AddAsync(Favorite favorite, CancellationToken cancellationToken = default)
    {
        var uniqueFilter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("userId", favorite.UserId),
            Builders<BsonDocument>.Filter.Eq("targetType", favorite.TargetType),
            Builders<BsonDocument>.Filter.Eq("targetId", favorite.TargetId));
        if (await favorites.Find(uniqueFilter).AnyAsync(cancellationToken)) return null;

        var document = new BsonDocument
        {
            ["_id"] = favorite.Id,
            ["userId"] = favorite.UserId,
            ["targetType"] = favorite.TargetType,
            ["targetId"] = favorite.TargetId,
            ["name"] = favorite.Name,
            ["photoUrl"] = favorite.PhotoUrl ?? string.Empty,
            ["rating"] = new BsonDecimal128(favorite.Rating),
            ["createdAt"] = favorite.CreatedAt
        };

        try
        {
            await favorites.InsertOneAsync(document, cancellationToken: cancellationToken);
            return favorite;
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            return null;
        }
    }

    public async Task<bool> DeleteAsync(string userId, string targetType, string targetId, CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("userId", userId),
            Builders<BsonDocument>.Filter.Eq("targetType", targetType),
            Builders<BsonDocument>.Filter.Eq("targetId", targetId));
        var result = await favorites.DeleteOneAsync(filter, cancellationToken);
        return result.DeletedCount > 0;
    }

    private static Favorite Map(BsonDocument document) => new()
    {
        Id = document.GetValue("_id").AsString,
        UserId = document.GetValue("userId").AsString,
        TargetType = document.GetValue("targetType").AsString,
        TargetId = document.GetValue("targetId").AsString,
        Name = document.GetValue("name").AsString,
        PhotoUrl = document.GetValue("photoUrl", string.Empty).AsString,
        Rating = document.GetValue("rating", 0m).ToDecimal(),
        CreatedAt = document.GetValue("createdAt").ToUniversalTime()
    };
}

/// <summary>Small read-only adapter for the provider snapshot used by Favorites until the full provider slice is ported.</summary>
public sealed class InMemoryFavoriteProviderLookup : IFavoriteProviderLookup
{
    private readonly Dictionary<string, FavoriteTarget> providers = new(StringComparer.Ordinal);
    private readonly object gate = new();

    public void AddPublished(string providerId, FavoriteTarget target)
    {
        lock (gate) providers[providerId] = target;
    }

    public Task<FavoriteTarget?> FindPublishedAsync(string providerId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate) return Task.FromResult(providers.GetValueOrDefault(providerId));
    }
}

public sealed class MongoFavoriteProviderLookup(IMongoDatabase database) : IFavoriteProviderLookup
{
    private readonly IMongoCollection<BsonDocument> providers = database.GetCollection<BsonDocument>("providers");

    public async Task<FavoriteTarget?> FindPublishedAsync(string providerId, CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("_id", providerId),
            Builders<BsonDocument>.Filter.Eq("status", "published"));
        var provider = await providers.Find(filter).FirstOrDefaultAsync(cancellationToken);
        if (provider is null) return null;

        var photoUrl = provider.GetValue("coverUrl", BsonNull.Value);
        if (photoUrl.IsBsonNull && provider.TryGetValue("gallery", out var gallery) && gallery.IsBsonArray)
        {
            photoUrl = gallery.AsBsonArray
                .Where(item => item.IsBsonDocument && item.AsBsonDocument.Contains("url"))
                .Select(item => item.AsBsonDocument.GetValue("url"))
                .FirstOrDefault() ?? BsonNull.Value;
        }

        var rating = provider.GetValue("rating", BsonNull.Value);
        var average = rating.IsBsonDocument ? rating.AsBsonDocument.GetValue("average", 0m).ToDecimal() : 0m;
        return new FavoriteTarget(
            provider.GetValue("businessName").AsString,
            photoUrl.IsBsonNull ? null : photoUrl.AsString,
            average);
    }
}
