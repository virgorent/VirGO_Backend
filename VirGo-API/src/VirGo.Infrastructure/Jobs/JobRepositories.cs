using System.Collections.Concurrent;
using System.Globalization;
using MongoDB.Bson;
using MongoDB.Driver;
using VirGo.Application.Common;
using VirGo.Application.Jobs;
using VirGo.Domain.Notifications;

namespace VirGo.Infrastructure.Jobs;

public sealed class InMemoryNoticeRepository : INoticeRepository
{
    private readonly ConcurrentDictionary<string, Notice> notices = new(StringComparer.Ordinal);

    internal void RemoveForUser(string userId)
    {
        foreach (var notice in notices.Values.Where(notice => notice.UserId == userId).ToArray()) notices.TryRemove(notice.Id, out _);
    }

    public IReadOnlyCollection<Notice> Notices => notices.Values.ToArray();

    public Task<bool> AddIfAbsentAsync(Notice notice, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notice);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(notices.TryAdd(notice.Id, notice));
    }

    public Task<IReadOnlyList<Notice>> ListAsync(string userId, PageRequest page, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<Notice> result = notices.Values
            .Where(notice => notice.UserId == userId)
            .OrderByDescending(notice => notice.CreatedAt)
            .ThenBy(notice => notice.Id, StringComparer.Ordinal)
            .Skip(page.Skip)
            .Take(page.Fetch)
            .ToArray();
        return Task.FromResult(result);
    }

    public async Task<Notice?> MarkReadAsync(string userId, string noticeId, DateTime readAt, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        while (notices.TryGetValue(noticeId, out var current))
        {
            if (current.UserId != userId) return null;
            if (current.ReadAt is not null) return current;
            var updated = current with { Read = true, ReadAt = readAt };
            if (notices.TryUpdate(noticeId, updated, current)) return updated;
        }

        return null;
    }

    public Task<long> MarkAllReadAsync(string userId, DateTime readAt, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        long modified = 0;
        foreach (var current in notices.Values.Where(notice => notice.UserId == userId && !notice.Read))
        {
            if (notices.TryUpdate(current.Id, current with { Read = true, ReadAt = readAt }, current)) modified++;
        }

        return Task.FromResult(modified);
    }
}

public sealed class MongoNoticeRepository(IMongoDatabase database) : INoticeRepository
{
    private readonly IMongoCollection<BsonDocument> notices = database.GetCollection<BsonDocument>("notices");

    public async Task<bool> AddIfAbsentAsync(Notice notice, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notice);
        var document = new BsonDocument
        {
            ["_id"] = notice.Id,
            ["userId"] = notice.UserId,
            ["kind"] = notice.Kind,
            ["title"] = notice.Title,
            ["body"] = notice.Body,
            ["link"] = notice.Link,
            ["read"] = notice.Read,
            ["createdAt"] = notice.CreatedAt,
            ["purgeAt"] = notice.PurgeAt
        };
        if (notice.ReadAt is DateTime readAt) document["readAt"] = readAt;

        try
        {
            await notices.InsertOneAsync(document, cancellationToken: cancellationToken);
            return true;
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    public async Task<IReadOnlyList<Notice>> ListAsync(string userId, PageRequest page, CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.Eq("userId", userId);
        var sort = Builders<BsonDocument>.Sort.Combine(
            Builders<BsonDocument>.Sort.Descending("createdAt"),
            Builders<BsonDocument>.Sort.Ascending("_id"));
        var documents = await notices.Find(filter)
            .Sort(sort)
            .Skip(page.Skip)
            .Limit(page.Fetch)
            .ToListAsync(cancellationToken);
        return documents.Select(Map).ToArray();
    }

    public async Task<Notice?> MarkReadAsync(string userId, string noticeId, DateTime readAt, CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("_id", noticeId),
            Builders<BsonDocument>.Filter.Eq("userId", userId),
            Builders<BsonDocument>.Filter.Exists("readAt", false));
        var update = Builders<BsonDocument>.Update
            .Set("read", true)
            .Set("readAt", readAt);
        var updated = await notices.FindOneAndUpdateAsync(
            filter,
            update,
            new FindOneAndUpdateOptions<BsonDocument> { ReturnDocument = ReturnDocument.After },
            cancellationToken);
        if (updated is not null) return Map(updated);

        var existing = await notices.Find(Builders<BsonDocument>.Filter.And(
                Builders<BsonDocument>.Filter.Eq("_id", noticeId),
                Builders<BsonDocument>.Filter.Eq("userId", userId)))
            .FirstOrDefaultAsync(cancellationToken);
        return existing is null ? null : Map(existing);
    }

    public async Task<long> MarkAllReadAsync(string userId, DateTime readAt, CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("userId", userId),
            Builders<BsonDocument>.Filter.Eq("read", false));
        var update = Builders<BsonDocument>.Update
            .Set("read", true)
            .Set("readAt", readAt);
        var result = await notices.UpdateManyAsync(filter, update, cancellationToken: cancellationToken);
        return result.ModifiedCount;
    }

    private static Notice Map(BsonDocument document) => new()
    {
        Id = document.GetValue("_id").AsString,
        UserId = document.GetValue("userId").AsString,
        Kind = document.GetValue("kind").AsString,
        Title = document.GetValue("title").AsString,
        Body = document.GetValue("body").AsString,
        Link = document.GetValue("link", string.Empty).AsString,
        Read = document.GetValue("read", false).AsBoolean,
        ReadAt = document.TryGetValue("readAt", out var readAt) && readAt.IsBsonDateTime ? readAt.ToUniversalTime() : null,
        CreatedAt = document.GetValue("createdAt").ToUniversalTime(),
        PurgeAt = document.GetValue("purgeAt").ToUniversalTime()
    };
}

public sealed class MongoQuoteExpiry(IMongoDatabase database) : IQuoteExpiry
{
    private static readonly string[] ExpirableStatuses = ["sent", "answered"];
    private readonly IMongoCollection<BsonDocument> quotes = database.GetCollection<BsonDocument>("quotes");

    public async Task<long> ExpireBeforeAsync(DateOnly today, DateTime now, CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.In("status", ExpirableStatuses),
            Builders<BsonDocument>.Filter.Or(
                Builders<BsonDocument>.Filter.Lt("eventDate", today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                Builders<BsonDocument>.Filter.And(
                    Builders<BsonDocument>.Filter.Eq("status", "answered"),
                    Builders<BsonDocument>.Filter.Or(
                        Builders<BsonDocument>.Filter.Lte("response.validUntil", now),
                        Builders<BsonDocument>.Filter.And(
                            Builders<BsonDocument>.Filter.Exists("response.validUntil", false),
                            Builders<BsonDocument>.Filter.Lte("updatedAt", now.AddDays(-15)))))));
        var update = Builders<BsonDocument>.Update
            .Set("status", "expired")
            .Set("updatedAt", now);
        var result = await quotes.UpdateManyAsync(filter, update, cancellationToken: cancellationToken);
        return result.ModifiedCount;
    }
}
