using MongoDB.Bson;
using MongoDB.Driver;
using VirGo.Application.Abstractions;
using VirGo.Infrastructure.Auth;

namespace VirGo.DatabaseTests;

public sealed class MongoAccountEraserReplicaSetTests
{
    [Fact]
    public async Task ErasingReviewAuthorUsesReplicaSetTransactionAndRecalculatesRating()
    {
        var connectionString = Environment.GetEnvironmentVariable("VIRGO_MONGO_REPLICA_URI");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Console.WriteLine("Mongo replica set test not run: set VIRGO_MONGO_REPLICA_URI to enable it.");
            return;
        }

        var client = new MongoClient(connectionString);
        var databaseName = $"virgo_eraser_test_{Guid.NewGuid():N}";
        var database = client.GetDatabase(databaseName);
        const string departingUserId = "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa";
        const string venueId = "bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb";
        const string remainingAuthorId = "cccccccc-cccc-4ccc-8ccc-cccccccccccc";
        try
        {
            await database.GetCollection<BsonDocument>("users").InsertOneAsync(new BsonDocument { ["_id"] = departingUserId });
            await database.GetCollection<BsonDocument>("venues").InsertOneAsync(new BsonDocument
            {
                ["_id"] = venueId,
                ["ownerId"] = "dddddddd-dddd-4ddd-8ddd-dddddddddddd",
                ["rating"] = new BsonDocument { ["average"] = new Decimal128(2.5m), ["count"] = 2 },
                ["updatedAt"] = new BsonDateTime(DateTime.UtcNow)
            });
            var reviews = database.GetCollection<BsonDocument>("reviews");
            await reviews.InsertManyAsync(
            [
                new BsonDocument { ["_id"] = Guid.NewGuid().ToString("D"), ["authorId"] = departingUserId, ["targetType"] = "venue", ["targetId"] = venueId, ["stars"] = 1 },
                new BsonDocument { ["_id"] = Guid.NewGuid().ToString("D"), ["authorId"] = remainingAuthorId, ["targetType"] = "venue", ["targetId"] = venueId, ["stars"] = 5 }
            ]);

            var eraser = new MongoAccountEraser(client, database, new NoOpCache(), new FixedClock());
            var result = await eraser.EraseAsync(departingUserId, "2099-01-01");

            Assert.Equal(VirGo.Application.Auth.DeleteAccountResult.Deleted, result);
            var venue = await database.GetCollection<BsonDocument>("venues").Find(Builders<BsonDocument>.Filter.Eq("_id", venueId)).SingleAsync();
            Assert.Equal(5m, venue["rating"]["average"].ToDecimal());
            Assert.Equal(1, venue["rating"]["count"].ToInt32());
            Assert.Equal(1, await reviews.CountDocumentsAsync(Builders<BsonDocument>.Filter.Eq("targetId", venueId)));
            Assert.False(await database.GetCollection<BsonDocument>("users").Find(Builders<BsonDocument>.Filter.Eq("_id", departingUserId)).AnyAsync());
        }
        finally
        {
            await client.DropDatabaseAsync(databaseName);
        }
    }

    private sealed class FixedClock : IClock
    {
        public DateTime UtcNow => new(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    }

    private sealed class NoOpCache : ICacheService
    {
        public Task<T> GetOrCreateAsync<T>(string key, Func<CancellationToken, Task<T>> factory, TimeSpan timeToLive, CancellationToken cancellationToken = default) => factory(cancellationToken);
        public Task RemoveAsync(string key, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
