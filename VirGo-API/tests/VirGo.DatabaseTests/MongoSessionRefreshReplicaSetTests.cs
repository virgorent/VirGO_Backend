using MongoDB.Bson;
using MongoDB.Driver;
using VirGo.Domain.Auth;
using VirGo.Infrastructure.Auth;

namespace VirGo.DatabaseTests;

public sealed class MongoSessionRefreshReplicaSetTests
{
    [MongoReplicaFact]
    public async Task RefreshRotatesTokenSlidesExpiryAndReplayDeletesSession()
    {
        var client = new MongoClient(Environment.GetEnvironmentVariable("VIRGO_MONGO_REPLICA_URI"));
        var databaseName = $"virgo_session_refresh_{Guid.NewGuid():N}";
        var database = client.GetDatabase(databaseName);
        var repository = new MongoSessionRepository(database);
        const string userId = "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa";
        const string sessionId = "bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb";
        const string initialHash = "initial-token-hash";
        const string replacementHash = "replacement-token-hash";
        var now = DateTime.UtcNow;
        try
        {
            await repository.AddAsync(new Session
            {
                Id = sessionId,
                UserId = userId,
                TokenHash = initialHash,
                CreatedAt = now,
                ExpiresAt = now.AddDays(30),
                PurgeAt = now.AddDays(37)
            });

            var rotated = await repository.RotateTokenAsync(initialHash, replacementHash, now, now.AddDays(30), now.AddDays(37));
            Assert.NotNull(rotated);
            Assert.Equal(replacementHash, rotated!.TokenHash);
            Assert.Contains(initialHash, rotated.UsedTokenHashes);
            Assert.Equal(new BsonDateTime(now.AddDays(30)).ToUniversalTime(), rotated.ExpiresAt);
            Assert.Equal(new BsonDateTime(now.AddDays(37)).ToUniversalTime(), rotated.PurgeAt);

            // Reusing an old token revokes the entire session, including the latest token.
            Assert.Null(await repository.RotateTokenAsync(initialHash, "third-token-hash", now.AddMinutes(1), now.AddDays(30), now.AddDays(37)));
            Assert.Null(await repository.FindAsync(sessionId, userId));

            var expiredSession = new Session
            {
                Id = Guid.NewGuid().ToString("D"),
                UserId = userId,
                TokenHash = Guid.NewGuid().ToString("N"),
                CreatedAt = now.AddDays(-31),
                ExpiresAt = now.AddSeconds(-1),
                PurgeAt = now.AddDays(6)
            };
            await repository.AddAsync(expiredSession);
            Assert.Null(await repository.RotateTokenAsync(expiredSession.TokenHash, "unused-replacement", now, now.AddDays(30), now.AddDays(37)));
            Assert.NotNull(await repository.FindAsync(expiredSession.Id, userId));

            var concurrentSessionId = Guid.NewGuid().ToString("D");
            const string concurrentHash = "concurrent-current-hash";
            await repository.AddAsync(new Session
            {
                Id = concurrentSessionId, UserId = userId, TokenHash = concurrentHash,
                CreatedAt = now, ExpiresAt = now.AddDays(30), PurgeAt = now.AddDays(37)
            });
            var concurrentResults = await Task.WhenAll(
                repository.RotateTokenAsync(concurrentHash, "concurrent-new-hash-1", now, now.AddDays(30), now.AddDays(37)),
                repository.RotateTokenAsync(concurrentHash, "concurrent-new-hash-2", now, now.AddDays(30), now.AddDays(37)));
            Assert.Single(concurrentResults, result => result is not null);
            Assert.Null(await repository.FindAsync(concurrentSessionId, userId));
        }
        finally
        {
            await client.DropDatabaseAsync(databaseName);
        }
    }
}
