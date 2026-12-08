using MongoDB.Bson;
using MongoDB.Driver;
using System.Globalization;
using VirGo.Application.Marketplace;
using VirGo.Infrastructure;

namespace VirGo.DatabaseTests;

public sealed class MongoVenueLifecycleReplicaSetTests
{
    [MongoReplicaFact]
    public async Task DeleteIsTransactionalAndPreservesHistoricalBookingsAndVenueDocument()
    {
        var client = new MongoClient(Environment.GetEnvironmentVariable("VIRGO_MONGO_REPLICA_URI"));
        var databaseName = $"virgo_venue_lifecycle_{Guid.NewGuid():N}";
        var database = client.GetDatabase(databaseName);
        const string venueId = "11111111-1111-4111-8111-111111111111";
        const string ownerId = "22222222-2222-4222-8222-222222222222";
        const string activeBookingId = "33333333-3333-4333-8333-333333333333";
        const string historyBookingId = "44444444-4444-4444-8444-444444444444";
        const string quoteId = "55555555-5555-4555-8555-555555555555";
        const string pastBlockId = "66666666-6666-4666-8666-666666666666";
        const string futureBlockId = "77777777-7777-4777-8777-777777777777";
        const string reviewId = "88888888-8888-4888-8888-888888888888";
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-6));
        var todayText = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var pastDate = today.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var futureDate = today.AddDays(20).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var now = DateTime.UtcNow;
        try
        {
            var venues = database.GetCollection<BsonDocument>("venues");
            await venues.InsertOneAsync(new BsonDocument
            {
                ["_id"] = venueId, ["ownerId"] = ownerId, ["status"] = "published",
                ["photos"] = new BsonArray { new BsonDocument { ["url"] = "https://example.test/photo.jpg", ["order"] = 0 } },
                ["createdAt"] = new BsonDateTime(now), ["updatedAt"] = new BsonDateTime(now)
            });
            var bookings = database.GetCollection<BsonDocument>("bookings");
            await bookings.InsertManyAsync(
            [
                new BsonDocument { ["_id"] = activeBookingId, ["venue"] = new BsonDocument { ["venueId"] = venueId }, ["date"] = futureDate, ["status"] = "confirmed" },
                new BsonDocument { ["_id"] = historyBookingId, ["venue"] = new BsonDocument { ["venueId"] = venueId, ["name"] = "Venue histórico" }, ["date"] = pastDate, ["status"] = "confirmed" }
            ]);
            await database.GetCollection<BsonDocument>("quotes").InsertOneAsync(new BsonDocument
            {
                ["_id"] = quoteId, ["target"] = new BsonDocument { ["type"] = "venue", ["id"] = venueId },
                ["status"] = "answered", ["updatedAt"] = new BsonDateTime(now)
            });
            var reviews = database.GetCollection<BsonDocument>("reviews");
            await reviews.InsertOneAsync(new BsonDocument
            {
                ["_id"] = reviewId, ["authorId"] = "99999999-9999-4999-8999-999999999999",
                ["targetType"] = "venue", ["targetId"] = venueId, ["stars"] = 5,
                ["text"] = "Reseña histórica", ["createdAt"] = new BsonDateTime(now)
            });
            await database.GetCollection<BsonDocument>("venueDates").InsertManyAsync(
            [
                new BsonDocument { ["_id"] = pastBlockId, ["venueId"] = venueId, ["date"] = pastDate, ["kind"] = "blocked" },
                new BsonDocument { ["_id"] = futureBlockId, ["venueId"] = venueId, ["date"] = futureDate, ["kind"] = "blocked" },
                new BsonDocument { ["_id"] = Guid.NewGuid().ToString("D"), ["venueId"] = venueId, ["date"] = futureDate, ["kind"] = "booked", ["bookingId"] = activeBookingId }
            ]);
            await database.GetCollection<BsonDocument>("favorites").InsertOneAsync(new BsonDocument
            {
                ["_id"] = Guid.NewGuid().ToString("D"), ["userId"] = ownerId, ["targetType"] = "venue", ["targetId"] = venueId
            });

            var repository = new MongoVenueRepository(database);
            Assert.Equal(VenueDeletionResult.ActiveBookings, await repository.DeleteAsync(venueId, ownerId, todayText, now));
            Assert.Equal("published", (await venues.Find(Builders<BsonDocument>.Filter.Eq("_id", venueId)).SingleAsync())["status"].AsString);

            await bookings.UpdateOneAsync(Builders<BsonDocument>.Filter.Eq("_id", activeBookingId), Builders<BsonDocument>.Update.Set("status", "cancelled"));
            Assert.Equal(VenueDeletionResult.Deleted, await repository.DeleteAsync(venueId, ownerId, todayText, now));

            var deleted = await venues.Find(Builders<BsonDocument>.Filter.Eq("_id", venueId)).SingleAsync();
            Assert.Equal("deleted", deleted["status"].AsString);
            Assert.True(deleted["deletedAt"].IsBsonDateTime);
            Assert.Equal("https://example.test/photo.jpg", deleted["photos"][0]["url"].AsString);
            Assert.Null(await repository.FindPublishedAsync(venueId));
            Assert.Empty(await repository.ListOwnedAsync(ownerId));
            Assert.Null(await repository.PublishAsync(venueId, ownerId));
            Assert.Equal("confirmed", (await bookings.Find(Builders<BsonDocument>.Filter.Eq("_id", historyBookingId)).SingleAsync())["status"].AsString);
            Assert.True(await reviews.Find(Builders<BsonDocument>.Filter.Eq("_id", reviewId)).AnyAsync());
            Assert.Equal("expired", (await database.GetCollection<BsonDocument>("quotes").Find(Builders<BsonDocument>.Filter.Eq("_id", quoteId)).SingleAsync())["status"].AsString);
            Assert.True(await database.GetCollection<BsonDocument>("venueDates").Find(Builders<BsonDocument>.Filter.Eq("_id", pastBlockId)).AnyAsync());
            Assert.False(await database.GetCollection<BsonDocument>("venueDates").Find(Builders<BsonDocument>.Filter.Eq("_id", futureBlockId)).AnyAsync());
            Assert.False(await database.GetCollection<BsonDocument>("favorites").Find(Builders<BsonDocument>.Filter.Eq("targetId", venueId)).AnyAsync());
        }
        finally
        {
            await client.DropDatabaseAsync(databaseName);
        }
    }

    [MongoReplicaFact]
    public async Task UnpublishOnlyMovesPublishedToDraftAndCannotRestoreDeletedVenue()
    {
        var client = new MongoClient(Environment.GetEnvironmentVariable("VIRGO_MONGO_REPLICA_URI"));
        var databaseName = $"virgo_unpublish_{Guid.NewGuid():N}";
        var database = client.GetDatabase(databaseName);
        const string venueId = "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa";
        const string legacyVenueId = "cccccccc-cccc-4ccc-8ccc-cccccccccccc";
        const string ownerId = "bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb";
        var publishedAt = new BsonDateTime(DateTime.UtcNow.AddDays(-4));
        try
        {
            var venues = database.GetCollection<BsonDocument>("venues");
            await venues.InsertOneAsync(new BsonDocument
            {
                ["_id"] = venueId, ["ownerId"] = ownerId, ["status"] = "draft",
                ["name"] = "Salón", ["shortName"] = "Salon", ["description"] = "Salón para la prueba de publicación.",
                ["address"] = "Centro", ["zone"] = "Centro", ["capacity"] = 10,
                ["price"] = new BsonDocument { ["base"] = new Decimal128(10m), ["unit"] = "hour", ["minHours"] = 1 },
                ["categories"] = new BsonArray(), ["amenities"] = new BsonArray(), ["photos"] = new BsonArray(),
                ["rating"] = new BsonDocument { ["average"] = new Decimal128(0m), ["count"] = 0 },
                ["createdAt"] = new BsonDateTime(DateTime.UtcNow), ["updatedAt"] = new BsonDateTime(DateTime.UtcNow)
            });
            await venues.InsertOneAsync(new BsonDocument { ["_id"] = legacyVenueId, ["ownerId"] = ownerId, ["status"] = "published" });
            var repository = new MongoVenueRepository(database);
            var published = await repository.PublishAsync(venueId, ownerId);
            Assert.NotNull(published?.PublishedAt);
            publishedAt = new BsonDateTime(published!.PublishedAt!.Value);
            Assert.Equal(VenueUnpublishResult.Unpublished, await repository.UnpublishAsync(venueId, ownerId, DateTime.UtcNow));
            var paused = await venues.Find(Builders<BsonDocument>.Filter.Eq("_id", venueId)).SingleAsync();
            Assert.Equal("draft", paused["status"].AsString);
            Assert.Equal(publishedAt, paused["publishedAt"].AsBsonDateTime);
            Assert.Equal(VenueUnpublishResult.NotPublished, await repository.UnpublishAsync(venueId, ownerId, DateTime.UtcNow));
            await venues.UpdateOneAsync(Builders<BsonDocument>.Filter.Eq("_id", venueId), Builders<BsonDocument>.Update.Set("status", "deleted"));
            Assert.Equal(VenueUnpublishResult.NotFound, await repository.UnpublishAsync(venueId, ownerId, DateTime.UtcNow));
            Assert.Null(await repository.PublishAsync(venueId, ownerId));

            Assert.Equal(VenueUnpublishResult.Unpublished, await repository.UnpublishAsync(legacyVenueId, ownerId, DateTime.UtcNow));
            var pausedLegacy = await venues.Find(Builders<BsonDocument>.Filter.Eq("_id", legacyVenueId)).SingleAsync();
            Assert.Equal("draft", pausedLegacy["status"].AsString);
            Assert.True(pausedLegacy["publishedAt"].IsBsonDateTime);
        }
        finally
        {
            await client.DropDatabaseAsync(databaseName);
        }
    }
}
