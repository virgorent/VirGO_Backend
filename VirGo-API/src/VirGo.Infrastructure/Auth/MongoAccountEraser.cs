using MongoDB.Bson;
using MongoDB.Driver;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Infrastructure.Caching;

namespace VirGo.Infrastructure.Auth;

/// <summary>
/// Borrado definitivo en MongoDB (spec 018 v1.1.0), en una sola transacción: o se borra todo o nada.
/// Incluye colecciones que la API aún no usa (chat, favoritos, reseñas, tarjetas, proveedores) para que el borrado
/// siga completo cuando se implementen.
/// </summary>
public sealed class MongoAccountEraser(IMongoClient client, IMongoDatabase database, ICacheService cache, IClock clock) : IAccountEraser
{
    private static readonly string[] ActiveBookingStatuses = ["pending_payment", "confirmed"];
    private static readonly string[] OpenQuoteStatuses = ["sent", "answered"];
    private static readonly string[] OwnedByUserId = ["sessions", "passwordResets", "notices", "paymentCards", "assistantMessages", "contactMessages"];
    private static readonly FilterDefinitionBuilder<BsonDocument> Filter = Builders<BsonDocument>.Filter;
    private static readonly UpdateDefinitionBuilder<BsonDocument> Update = Builders<BsonDocument>.Update;

    public async Task<bool> HasActiveBookingsAsync(string userId, string today, CancellationToken cancellationToken = default)
    {
        var venueIds = await IdsAsync("venues", Filter.Eq("ownerId", userId), cancellationToken);
        var party = venueIds.Count > 0
            ? Filter.Or(Filter.Eq("clientId", userId), Filter.In("venue.venueId", venueIds))
            : Filter.Eq("clientId", userId);
        var filter = Filter.And(party, Filter.In("status", ActiveBookingStatuses), Filter.Gte("date", today));
        return await Collection("bookings").Find(filter).Limit(1).AnyAsync(cancellationToken);
    }

    public async Task<bool> EraseAsync(string userId, CancellationToken cancellationToken = default)
    {
        var venueIds = await IdsAsync("venues", Filter.Eq("ownerId", userId), cancellationToken);
        var providerIds = await IdsAsync("providers", Filter.Eq("userId", userId), cancellationToken);
        var eventIds = await IdsAsync("events", Filter.Eq("ownerId", userId), cancellationToken);
        var conversationIds = await IdsAsync("conversations", Filter.Or(Filter.Eq("clientId", userId), Filter.Eq("targetUserId", userId)), cancellationToken);
        var quoteIds = await IdsAsync("quotes", Filter.Eq("clientId", userId), cancellationToken);
        var targetIds = venueIds.Concat(providerIds).ToArray();
        // Id nuevo y aleatorio: conserva la unicidad de los índices sin poder ligarse a la persona.
        var tombstone = Guid.NewGuid().ToString("D");
        var now = new BsonDateTime(clock.UtcNow);

        using var session = await client.StartSessionAsync(cancellationToken: cancellationToken);
        var deleted = await session.WithTransactionAsync(
            async (transaction, token) =>
            {
                // 1. Cotizaciones abiertas que ya nadie va a atender.
                var openQuotes = Filter.In("status", OpenQuoteStatuses);
                await Collection("quotes").UpdateManyAsync(transaction, Filter.And(Filter.Eq("clientId", userId), openQuotes),
                    Update.Set("status", "expired").Set("updatedAt", now), cancellationToken: token);
                if (targetIds.Length > 0)
                {
                    await Collection("quotes").UpdateManyAsync(transaction, Filter.And(Filter.In("target.id", targetIds), openQuotes),
                        Update.Set("status", "expired").Set("updatedAt", now), cancellationToken: token);
                }

                // 2. Historial que la otra parte necesita, sin datos de quien se fue.
                await Collection("quotes").UpdateManyAsync(transaction, Filter.Eq("clientId", userId),
                    Update.Set("clientId", tombstone).Set("clientName", DeletedAccount.DisplayName).Unset("message").Set("updatedAt", now),
                    cancellationToken: token);
                await Collection("bookings").UpdateManyAsync(transaction, Filter.Eq("clientId", userId),
                    Update.Set("clientId", tombstone).Set("clientName", DeletedAccount.DisplayName).Unset("idempotencyKey").Set("updatedAt", now),
                    cancellationToken: token);
                if (quoteIds.Count > 0)
                {
                    await Collection("gigs").UpdateManyAsync(transaction, Filter.In("quoteId", quoteIds),
                        Update.Set("clientName", DeletedAccount.DisplayName), cancellationToken: token);
                }

                // 3. Datos propios.
                await DeleteManyAsync(transaction, "messages", Filter.In("conversationId", conversationIds), token);
                await DeleteManyAsync(transaction, "conversations", Filter.In("_id", conversationIds), token);
                await DeleteManyAsync(transaction, "eventGuests", Filter.In("eventId", eventIds), token);
                await DeleteManyAsync(transaction, "eventTasks", Filter.In("eventId", eventIds), token);
                await DeleteManyAsync(transaction, "events", Filter.Eq("ownerId", userId), token);
                await DeleteManyAsync(transaction, "venueDates", Filter.In("venueId", venueIds), token);
                await DeleteManyAsync(transaction, "venues", Filter.Eq("ownerId", userId), token);
                await DeleteManyAsync(transaction, "gigs", Filter.In("providerId", providerIds), token);
                await DeleteManyAsync(transaction, "providers", Filter.Eq("userId", userId), token);
                await DeleteManyAsync(transaction, "monthlyStats", Filter.In("targetId", targetIds), token);
                await DeleteManyAsync(transaction, "favorites", Filter.Or(Filter.Eq("userId", userId), Filter.In("targetId", targetIds)), token);
                await DeleteManyAsync(transaction, "reviews", Filter.Or(Filter.Eq("authorId", userId), Filter.In("targetId", targetIds)), token);
                foreach (var name in OwnedByUserId)
                {
                    await DeleteManyAsync(transaction, name, Filter.Eq("userId", userId), token);
                }

                var user = await Collection("users").DeleteOneAsync(transaction, Filter.Eq("_id", userId), cancellationToken: token);
                return user.DeletedCount == 1;
            },
            cancellationToken: cancellationToken);

        await CachedVenueRepository.InvalidateOwnerAsync(cache, userId, venueIds, cancellationToken);
        return deleted;
    }

    private Task<DeleteResult> DeleteManyAsync(IClientSessionHandle transaction, string collection, FilterDefinition<BsonDocument> filter, CancellationToken cancellationToken) =>
        Collection(collection).DeleteManyAsync(transaction, filter, cancellationToken: cancellationToken);

    private async Task<IReadOnlyList<string>> IdsAsync(string collection, FilterDefinition<BsonDocument> filter, CancellationToken cancellationToken)
    {
        var documents = await Collection(collection).Find(filter).Project(Builders<BsonDocument>.Projection.Include("_id")).ToListAsync(cancellationToken);
        return documents.Select(document => document["_id"].AsString).ToArray();
    }

    private IMongoCollection<BsonDocument> Collection(string name) => database.GetCollection<BsonDocument>(name);
}
