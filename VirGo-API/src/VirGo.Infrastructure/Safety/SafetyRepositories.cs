using MongoDB.Bson;
using MongoDB.Driver;
using VirGo.Application.Safety;

namespace VirGo.Infrastructure.Safety;

public sealed class InMemoryReportRepository : IReportRepository
{
    private readonly List<Report> reports = [];
    private readonly Lock gate = new();

    public Task<Report> AddIfAbsentAsync(Report report, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            var existing = reports.FirstOrDefault(item =>
                item.UserId == report.UserId && item.TargetType == report.TargetType && item.TargetId == report.TargetId);
            if (existing is not null) return Task.FromResult(existing);
            reports.Add(report);
            return Task.FromResult(report);
        }
    }

    // Borrado definitivo (spec 018).
    internal void RemoveForUser(string userId)
    {
        lock (gate) reports.RemoveAll(item => item.UserId == userId);
    }
}

public sealed class InMemoryBlockRepository : IBlockRepository
{
    private readonly List<Block> blocks = [];
    private readonly Lock gate = new();

    public Task AddAsync(Block block, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (!blocks.Any(item => item.UserId == block.UserId && item.BlockedUserId == block.BlockedUserId)) blocks.Add(block);
        }
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string userId, string blockedUserId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate) blocks.RemoveAll(item => item.UserId == userId && item.BlockedUserId == blockedUserId);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Block>> ListAsync(string userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            return Task.FromResult<IReadOnlyList<Block>>(
                blocks.Where(item => item.UserId == userId).OrderByDescending(item => item.CreatedAt).ToArray());
        }
    }

    public Task<bool> IsBlockedEitherWayAsync(string firstUserId, string secondUserId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            return Task.FromResult(blocks.Any(item =>
                (item.UserId == firstUserId && item.BlockedUserId == secondUserId)
                || (item.UserId == secondUserId && item.BlockedUserId == firstUserId)));
        }
    }

    // Borrado definitivo (spec 018): los bloqueos que hizo la persona y los que recibió.
    internal void RemoveForUser(string userId)
    {
        lock (gate) blocks.RemoveAll(item => item.UserId == userId || item.BlockedUserId == userId);
    }
}

/// <summary>Colección <c>reports</c> (índice único por persona y objetivo).</summary>
public sealed class MongoReportRepository(IMongoDatabase database) : IReportRepository
{
    private static readonly FilterDefinitionBuilder<BsonDocument> Filter = Builders<BsonDocument>.Filter;
    private readonly IMongoCollection<BsonDocument> reports = database.GetCollection<BsonDocument>("reports");

    public async Task<Report> AddIfAbsentAsync(Report report, CancellationToken cancellationToken = default)
    {
        var key = Filter.And(
            Filter.Eq("userId", report.UserId),
            Filter.Eq("targetType", report.TargetType),
            Filter.Eq("targetId", report.TargetId));
        var document = new BsonDocument
        {
            ["_id"] = report.Id,
            ["userId"] = report.UserId,
            ["targetType"] = report.TargetType,
            ["targetId"] = report.TargetId,
            ["reason"] = report.Reason,
            ["status"] = report.Status,
            ["createdAt"] = new BsonDateTime(report.CreatedAt)
        };
        if (report.Details is not null) document["details"] = report.Details;

        try
        {
            await reports.InsertOneAsync(document, cancellationToken: cancellationToken);
            return report;
        }
        catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            var existing = await reports.Find(key).FirstOrDefaultAsync(cancellationToken);
            return existing is null ? report : ToReport(existing);
        }
    }

    private static Report ToReport(BsonDocument document) => new(
        document["_id"].AsString,
        document["userId"].AsString,
        document["targetType"].AsString,
        document["targetId"].AsString,
        document["reason"].AsString,
        document.TryGetValue("details", out var details) ? details.AsString : null,
        document["status"].AsString,
        document["createdAt"].ToUniversalTime());
}

/// <summary>Colección <c>blocks</c> (índice único por persona y bloqueado).</summary>
public sealed class MongoBlockRepository(IMongoDatabase database) : IBlockRepository
{
    private static readonly FilterDefinitionBuilder<BsonDocument> Filter = Builders<BsonDocument>.Filter;
    private readonly IMongoCollection<BsonDocument> blocks = database.GetCollection<BsonDocument>("blocks");

    public async Task AddAsync(Block block, CancellationToken cancellationToken = default)
    {
        var update = Builders<BsonDocument>.Update
            .SetOnInsert("_id", block.Id)
            .SetOnInsert("createdAt", new BsonDateTime(block.CreatedAt));
        try
        {
            await blocks.UpdateOneAsync(Pair(block.UserId, block.BlockedUserId), update, new UpdateOptions { IsUpsert = true }, cancellationToken);
        }
        catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            // Dos bloqueos simultáneos: el otro ya lo guardó.
        }
    }

    public Task RemoveAsync(string userId, string blockedUserId, CancellationToken cancellationToken = default) =>
        blocks.DeleteOneAsync(Pair(userId, blockedUserId), cancellationToken);

    public async Task<IReadOnlyList<Block>> ListAsync(string userId, CancellationToken cancellationToken = default)
    {
        var documents = await blocks.Find(Filter.Eq("userId", userId))
            .Sort(Builders<BsonDocument>.Sort.Descending("createdAt"))
            .Limit(500)
            .ToListAsync(cancellationToken);
        return documents.Select(document => new Block(
            document["_id"].AsString,
            document["userId"].AsString,
            document["blockedUserId"].AsString,
            document["createdAt"].ToUniversalTime())).ToArray();
    }

    public async Task<bool> IsBlockedEitherWayAsync(string firstUserId, string secondUserId, CancellationToken cancellationToken = default) =>
        await blocks.Find(Filter.Or(Pair(firstUserId, secondUserId), Pair(secondUserId, firstUserId))).AnyAsync(cancellationToken);

    private static FilterDefinition<BsonDocument> Pair(string userId, string blockedUserId) =>
        Filter.And(Filter.Eq("userId", userId), Filter.Eq("blockedUserId", blockedUserId));
}
