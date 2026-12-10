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
    private static readonly string[] OwnedByUserId = ["sessions", "passwordResets", "notices", "paymentCards", "assistantMessages", "contactMessages", "devices", "reports", "blocks", "mfaChallenges"];
    private static readonly FilterDefinitionBuilder<BsonDocument> Filter = Builders<BsonDocument>.Filter;
    private static readonly UpdateDefinitionBuilder<BsonDocument> Update = Builders<BsonDocument>.Update;

    public async Task<DeleteAccountResult> EraseAsync(string userId, string today, CancellationToken cancellationToken = default)
    {
        // Id nuevo y aleatorio: conserva la unicidad de los índices sin poder ligarse a la persona.
        var tombstone = Guid.NewGuid().ToString("D");
        var now = new BsonDateTime(clock.UtcNow);
        IReadOnlyList<string> venueIds = [];
        var reviewRatingOwners = new List<(string OwnerId, string VenueId)>();

        using var session = await client.StartSessionAsync(cancellationToken: cancellationToken);
        var result = await session.WithTransactionAsync(
            async (transaction, token) =>
            {
                reviewRatingOwners.Clear();
                // Lecturas dentro de la transacción: la revisión de reservas y el borrado ven el mismo estado.
                venueIds = await IdsAsync(transaction, "venues", Filter.Eq("ownerId", userId), token);
                var party = venueIds.Count > 0
                    ? Filter.Or(Filter.Eq("clientId", userId), Filter.In("venue.venueId", venueIds))
                    : Filter.Eq("clientId", userId);
                var active = Filter.And(party, Filter.In("status", ActiveBookingStatuses), Filter.Gte("date", today));
                if (await Collection("bookings").Find(transaction, active).Limit(1).AnyAsync(token)) return DeleteAccountResult.ActiveBookings;

                var providerIds = await IdsAsync(transaction, "providers", Filter.Eq("userId", userId), token);
                var eventIds = await IdsAsync(transaction, "events", Filter.Eq("ownerId", userId), token);
                var conversationIds = await IdsAsync(transaction, "conversations", Filter.Or(Filter.Eq("clientId", userId), Filter.Eq("targetUserId", userId)), token);
                var quoteIds = await IdsAsync(transaction, "quotes", Filter.Eq("clientId", userId), token);
                var targetIds = venueIds.Concat(providerIds).ToArray();
                var authoredVenueReviews = Filter.And(Filter.Eq("authorId", userId), Filter.Eq("targetType", "venue"));
                if (venueIds.Count > 0) authoredVenueReviews = Filter.And(authoredVenueReviews, Filter.Nin("targetId", venueIds));
                var affectedVenueIds = await Collection("reviews").Find(transaction, authoredVenueReviews)
                    .Project(Builders<BsonDocument>.Projection.Include("targetId"))
                    .ToListAsync(token);
                foreach (var affectedVenueId in affectedVenueIds.Select(document => document.GetValue("targetId", string.Empty).AsString).Distinct(StringComparer.Ordinal))
                {
                    var venueOwner = await Collection("venues").Find(transaction, Filter.Eq("_id", affectedVenueId))
                        .Project(Builders<BsonDocument>.Projection.Include("ownerId"))
                        .FirstOrDefaultAsync(token);
                    if (venueOwner is not null) reviewRatingOwners.Add((venueOwner.GetValue("ownerId", string.Empty).AsString, affectedVenueId));
                }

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
                foreach (var affectedVenueId in reviewRatingOwners.Select(item => item.VenueId).Distinct(StringComparer.Ordinal))
                {
                    var remainingReviews = await Collection("reviews").Find(transaction,
                            Filter.And(Filter.Eq("targetType", "venue"), Filter.Eq("targetId", affectedVenueId)))
                        .Project(Builders<BsonDocument>.Projection.Include("stars"))
                        .ToListAsync(token);
                    var count = remainingReviews.Count;
                    var average = count == 0 ? 0m : remainingReviews.Sum(review => review.GetValue("stars", 0).ToInt32()) / (decimal)count;
                    await Collection("venues").UpdateOneAsync(
                        transaction,
                        Filter.Eq("_id", affectedVenueId),
                        Update.Set("rating.average", new BsonDecimal128(average)).Set("rating.count", count).Set("updatedAt", now),
                        cancellationToken: token);
                }
                foreach (var name in OwnedByUserId)
                {
                    await DeleteManyAsync(transaction, name, Filter.Eq("userId", userId), token);
                }
                // Spec 113: también los bloqueos que otras personas le hicieron.
                await DeleteManyAsync(transaction, "blocks", Filter.Eq("blockedUserId", userId), token);

                var user = await Collection("users").DeleteOneAsync(transaction, Filter.Eq("_id", userId), cancellationToken: token);
                return user.DeletedCount == 1 ? DeleteAccountResult.Deleted : DeleteAccountResult.NotFound;
            },
            cancellationToken: cancellationToken);

        if (result == DeleteAccountResult.Deleted)
        {
            await CachedVenueRepository.InvalidateOwnerAsync(cache, userId, venueIds, cancellationToken);
            foreach (var ownerGroup in reviewRatingOwners.GroupBy(item => item.OwnerId, StringComparer.Ordinal))
            {
                await CachedVenueRepository.InvalidateOwnerAsync(cache, ownerGroup.Key, ownerGroup.Select(item => item.VenueId).Distinct(StringComparer.Ordinal).ToArray(), cancellationToken);
            }
        }
        return result;
    }

    private Task<DeleteResult> DeleteManyAsync(IClientSessionHandle transaction, string collection, FilterDefinition<BsonDocument> filter, CancellationToken cancellationToken) =>
        Collection(collection).DeleteManyAsync(transaction, filter, cancellationToken: cancellationToken);

    private async Task<IReadOnlyList<string>> IdsAsync(IClientSessionHandle transaction, string collection, FilterDefinition<BsonDocument> filter, CancellationToken cancellationToken)
    {
        var documents = await Collection(collection).Find(transaction, filter).Project(Builders<BsonDocument>.Projection.Include("_id")).ToListAsync(cancellationToken);
        return documents.Select(document => document["_id"].AsString).ToArray();
    }

    private IMongoCollection<BsonDocument> Collection(string name) => database.GetCollection<BsonDocument>(name);
}
