using MongoDB.Bson;
using MongoDB.Driver;
using VirGo.Application.Abstractions;
using VirGo.Application.Common;
using VirGo.Application.Providers;
using VirGo.Domain.Marketplace;
using VirGo.Domain.Providers;
using VirGo.Infrastructure.Caching;

namespace VirGo.Infrastructure;

// Proveedores, agenda y lectura de reseñas (specs 034–041). En memoria para desarrollo y pruebas; MongoDB en producción.
public sealed class InMemoryProviderRepository : IProviderRepository
{
    // Borrado definitivo (spec 018).
    internal string[] RemoveForUser(string userId)
    {
        lock (providers)
        {
            var ids = providers.Where(provider => provider.UserId == userId).Select(provider => provider.Id).ToArray();
            providers.RemoveAll(provider => provider.UserId == userId);
            return ids;
        }
    }

    public const string DemoProviderId = "33333333-3333-4333-8333-333333333333";

    private readonly List<Provider> providers =
    [
        new Provider
        {
            Id = DemoProviderId,
            UserId = "44444444-4444-4444-8444-444444444444",
            BusinessName = "Banquetes Demo",
            Category = "Catering",
            Description = "Banquetes para bodas y eventos sociales en Querétaro.",
            Pricing = "per_person",
            ResponseTime = "Menos de 24 h",
            Zones = ["Centro", "Juriquilla"],
            Packages = [new ProviderPackage("pkg-1", "Menú de tres tiempos", 450m, "Entrada, plato fuerte y postre")],
            Gallery = [new ProviderPhoto("https://images.unsplash.com/photo-1555244162-803834f70033", 0)],
            RatingAverage = 4.8,
            RatingCount = 12,
            Status = "published",
            CreatedAt = new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc),
            UpdatedAt = new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc)
        }
    ];

    public Task<IReadOnlyList<Provider>> ListPublishedAsync(ProviderFilter filter, PageRequest? page = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        page ??= PageRequest.First;
        lock (providers)
        {
            return Task.FromResult<IReadOnlyList<Provider>>(providers
                .Where(provider => provider.Status == "published" && filter.Matches(provider))
                .OrderBy(provider => provider.Category, StringComparer.Ordinal).ThenBy(provider => provider.BusinessName, StringComparer.Ordinal).ThenBy(provider => provider.Id, StringComparer.Ordinal)
                .Skip(page.Skip).Take(page.Fetch).ToArray());
        }
    }

    public Task<Provider?> FindPublishedAsync(string id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (providers) return Task.FromResult(providers.FirstOrDefault(provider => provider.Id == id && provider.Status == "published"));
    }

    public Task<Provider?> FindByUserAsync(string userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (providers) return Task.FromResult(providers.FirstOrDefault(provider => provider.UserId == userId));
    }

    public Task<bool> CreateAsync(Provider provider, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (providers)
        {
            if (providers.Any(current => current.UserId == provider.UserId)) return Task.FromResult(false);
            providers.Add(provider);
            return Task.FromResult(true);
        }
    }

    public Task UpdateAsync(Provider provider, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (providers)
        {
            var index = providers.FindIndex(current => current.Id == provider.Id);
            if (index >= 0) providers[index] = provider;
        }

        return Task.CompletedTask;
    }
}

public sealed class InMemoryGigRepository : IGigRepository
{
    private readonly List<Gig> gigs = [];

    internal void RemoveForProviders(IReadOnlyCollection<string> providerIds)
    {
        lock (gigs) gigs.RemoveAll(gig => providerIds.Contains(gig.ProviderId, StringComparer.Ordinal));
    }

    public Task<IReadOnlyList<Gig>> ListAsync(string providerId, PageRequest? page = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        page ??= PageRequest.First;
        lock (gigs)
        {
            return Task.FromResult<IReadOnlyList<Gig>>(gigs.Where(gig => gig.ProviderId == providerId)
                .OrderBy(gig => gig.Date, StringComparer.Ordinal).ThenBy(gig => gig.Start, StringComparer.Ordinal).ThenBy(gig => gig.Id, StringComparer.Ordinal)
                .Skip(page.Skip).Take(page.Fetch).ToArray());
        }
    }

    public Task<IReadOnlyList<Gig>> ListBetweenAsync(string providerId, string fromDate, string toDate, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gigs)
        {
            return Task.FromResult<IReadOnlyList<Gig>>(gigs.Where(gig => gig.ProviderId == providerId
                && string.CompareOrdinal(gig.Date, fromDate) >= 0 && string.CompareOrdinal(gig.Date, toDate) <= 0).ToArray());
        }
    }

    public Task<Gig?> FindAsync(string id, string providerId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gigs) return Task.FromResult(gigs.FirstOrDefault(gig => gig.Id == id && gig.ProviderId == providerId));
    }

    public Task AddAsync(Gig gig, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gigs) gigs.Add(gig);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Gig gig, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gigs)
        {
            var index = gigs.FindIndex(current => current.Id == gig.Id && current.ProviderId == gig.ProviderId);
            if (index >= 0) gigs[index] = gig;
        }

        return Task.CompletedTask;
    }

    public Task<bool> DeleteAsync(string id, string providerId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gigs) return Task.FromResult(gigs.RemoveAll(gig => gig.Id == id && gig.ProviderId == providerId) == 1);
    }
}

public sealed class InMemoryReviewReader(InMemoryVenueRepository venues, ICacheService cache) : IReviewRepository
{
    private readonly List<ReviewRecord> reviews =
    [
        new ReviewRecord(
            "66666666-6666-4666-8666-666666666666",
            "venue",
            InMemoryVenueRepository.DemoVenueId,
            "55555555-5555-4555-8555-555555555555",
            "Ana T.",
            5,
            "Un lugar excelente para celebrar.",
            "77777777-7777-4777-8777-777777777777",
            new DateTime(2026, 11, 20, 18, 0, 0, DateTimeKind.Utc),
            null)
    ];
    private readonly Lock gate = new();

    internal async Task RemoveForUserOrTargetsAsync(string userId, IReadOnlyCollection<string> targetIds, CancellationToken cancellationToken)
    {
        Venue[] updatedVenues;
        lock (gate)
        {
            var affectedVenueIds = reviews
                .Where(review => review.AuthorId == userId && review.TargetType == "venue" && !targetIds.Contains(review.TargetId, StringComparer.Ordinal))
                .Select(review => review.TargetId)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            reviews.RemoveAll(review => review.AuthorId == userId || targetIds.Contains(review.TargetId, StringComparer.Ordinal));
            updatedVenues = affectedVenueIds.Select(venueId =>
            {
                var remaining = reviews.Where(review => review.TargetType == "venue" && review.TargetId == venueId).ToArray();
                var count = remaining.Length;
                var average = count == 0 ? 0m : remaining.Sum(review => review.Stars) / (decimal)count;
                return venues.SetReviewRating(venueId, average, count);
            }).Where(venue => venue is not null).Cast<Venue>().ToArray();
        }

        foreach (var venue in updatedVenues)
        {
            await CachedVenueRepository.InvalidateOwnerAsync(cache, venue.OwnerId, [venue.Id], cancellationToken);
        }
    }

    public Task<IReadOnlyList<PublicReview>> ListAsync(string targetType, string targetId, PageRequest? page = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        page ??= PageRequest.First;
        lock (gate)
        {
            return Task.FromResult<IReadOnlyList<PublicReview>>(reviews
                .Where(review => review.TargetType == targetType && review.TargetId == targetId)
                .OrderByDescending(review => review.CreatedAt).ThenBy(review => review.Id, StringComparer.Ordinal)
                .Skip(page.Skip).Take(page.Fetch)
                .Select(ToPublic).ToArray());
        }
    }

    public Task<ReviewRecord?> FindByIdAsync(string reviewId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate) return Task.FromResult(reviews.FirstOrDefault(review => review.Id == reviewId));
    }

    public async Task<ReviewCreateResult> CreateVenueReviewAsync(ReviewRecord review, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Venue? updatedVenue;
        lock (gate)
        {
            if (reviews.Any(existing => existing.TargetType == review.TargetType && existing.TargetId == review.TargetId && existing.AuthorId == review.AuthorId))
            {
                return ReviewCreateResult.Duplicate;
            }

            updatedVenue = venues.AddReviewRating(review.TargetId, review.Stars);
            if (updatedVenue is null) return ReviewCreateResult.VenueNotFound;
            reviews.Add(review);
        }

        await CachedVenueRepository.InvalidateOwnerAsync(cache, updatedVenue.OwnerId, [updatedVenue.Id], cancellationToken);
        return ReviewCreateResult.Created;
    }

    public Task<ReviewRecord?> SetReplyAsync(string reviewId, string targetType, string targetId, ReviewReply reply, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            var index = reviews.FindIndex(review => review.Id == reviewId && review.TargetType == targetType && review.TargetId == targetId);
            if (index < 0) return Task.FromResult<ReviewRecord?>(null);
            var updated = reviews[index] with { Reply = reply };
            reviews[index] = updated;
            return Task.FromResult<ReviewRecord?>(updated);
        }
    }

    public async Task<ReviewRecord?> UpdateByAuthorAsync(string reviewId, string authorId, int stars, string text, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ReviewRecord updated;
        Venue? venue = null;
        lock (gate)
        {
            var index = reviews.FindIndex(review => review.Id == reviewId && review.AuthorId == authorId);
            if (index < 0) return null;
            updated = reviews[index] with { Stars = stars, Text = text };
            reviews[index] = updated;
            if (updated.TargetType == "venue") venue = RecalculateVenueLocked(updated.TargetId);
        }

        if (venue is not null) await CachedVenueRepository.InvalidateOwnerAsync(cache, venue.OwnerId, [venue.Id], cancellationToken);
        return updated;
    }

    public async Task<bool> DeleteByAuthorAsync(string reviewId, string authorId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Venue? venue = null;
        lock (gate)
        {
            var current = reviews.FirstOrDefault(review => review.Id == reviewId && review.AuthorId == authorId);
            if (current is null) return false;
            reviews.Remove(current);
            if (current.TargetType == "venue") venue = RecalculateVenueLocked(current.TargetId);
        }

        if (venue is not null) await CachedVenueRepository.InvalidateOwnerAsync(cache, venue.OwnerId, [venue.Id], cancellationToken);
        return true;
    }

    private Venue? RecalculateVenueLocked(string venueId)
    {
        var remaining = reviews.Where(review => review.TargetType == "venue" && review.TargetId == venueId).ToArray();
        var average = remaining.Length == 0 ? 0m : remaining.Sum(review => review.Stars) / (decimal)remaining.Length;
        return venues.SetReviewRating(venueId, average, remaining.Length);
    }

    private static PublicReview ToPublic(ReviewRecord review) => new(
        review.Id,
        review.AuthorName,
        review.Stars,
        review.Text,
        review.CreatedAt,
        review.Reply?.Text,
        review.Reply?.At,
        review.AuthorId);
}

public sealed class MongoProviderRepository(IMongoDatabase database) : IProviderRepository
{
    private readonly IMongoCollection<BsonDocument> providers = database.GetCollection<BsonDocument>("providers");

    public async Task<IReadOnlyList<Provider>> ListPublishedAsync(ProviderFilter filter, PageRequest? page = null, CancellationToken cancellationToken = default)
    {
        page ??= PageRequest.First;
        var builder = Builders<BsonDocument>.Filter;
        var filters = new List<FilterDefinition<BsonDocument>> { builder.Eq("status", "published") };
        if (filter.Category is not null) filters.Add(builder.Eq("category", filter.Category));
        if (filter.Zone is not null) filters.Add(builder.AnyEq("zones", filter.Zone));
        if (filter.MinPrice is not null || filter.MaxPrice is not null)
        {
            var price = new BsonDocument();
            if (filter.MinPrice is { } min) price["$gte"] = new BsonDecimal128(min);
            if (filter.MaxPrice is { } max) price["$lte"] = new BsonDecimal128(max);
            filters.Add(new BsonDocument("packages", new BsonDocument("$elemMatch", new BsonDocument("price", price))));
        }

        if (filter.MinRating is { } rating) filters.Add(builder.Gte("rating.average", rating));
        if (filter.Query is { } query)
        {
            // El texto se escapa: nunca se interpreta como expresión regular del usuario.
            var pattern = new BsonRegularExpression(System.Text.RegularExpressions.Regex.Escape(query), "i");
            filters.Add(builder.Or(builder.Regex("businessName", pattern), builder.Regex("description", pattern)));
        }
        var documents = await providers.Find(Builders<BsonDocument>.Filter.And(filters))
            .Sort(Builders<BsonDocument>.Sort.Ascending("category").Ascending("businessName").Ascending("_id"))
            .Skip(page.Skip)
            .Limit(page.Fetch)
            .ToListAsync(cancellationToken);
        return documents.Select(Map).ToArray();
    }

    public async Task<Provider?> FindPublishedAsync(string id, CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.And(Builders<BsonDocument>.Filter.Eq("_id", id), Builders<BsonDocument>.Filter.Eq("status", "published"));
        var document = await providers.Find(filter).FirstOrDefaultAsync(cancellationToken);
        return document is null ? null : Map(document);
    }

    public async Task<Provider?> FindByUserAsync(string userId, CancellationToken cancellationToken = default)
    {
        var document = await providers.Find(Builders<BsonDocument>.Filter.Eq("userId", userId)).FirstOrDefaultAsync(cancellationToken);
        return document is null ? null : Map(document);
    }

    public async Task<bool> CreateAsync(Provider provider, CancellationToken cancellationToken = default)
    {
        try
        {
            await providers.InsertOneAsync(ToDocument(provider), cancellationToken: cancellationToken);
            return true;
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    public Task UpdateAsync(Provider provider, CancellationToken cancellationToken = default) =>
        providers.ReplaceOneAsync(
            Builders<BsonDocument>.Filter.And(Builders<BsonDocument>.Filter.Eq("_id", provider.Id), Builders<BsonDocument>.Filter.Eq("userId", provider.UserId)),
            ToDocument(provider),
            cancellationToken: cancellationToken);

    internal static BsonDocument ToDocument(Provider provider)
    {
        var document = new BsonDocument
        {
            ["_id"] = provider.Id,
            ["userId"] = provider.UserId,
            ["businessName"] = provider.BusinessName,
            ["category"] = provider.Category,
            ["description"] = provider.Description,
            ["zones"] = new BsonArray(provider.Zones),
            ["packages"] = new BsonArray(provider.Packages.Select(package => new BsonDocument
            {
                ["id"] = package.Id,
                ["name"] = package.Name,
                ["price"] = new BsonDecimal128(package.Price),
                ["includes"] = package.Includes
            })),
            ["gallery"] = new BsonArray(provider.Gallery.Select(photo => new BsonDocument { ["url"] = photo.Url, ["order"] = photo.Order })),
            ["rating"] = new BsonDocument { ["average"] = provider.RatingAverage, ["count"] = provider.RatingCount },
            ["status"] = provider.Status,
            ["pricing"] = provider.Pricing,
            ["responseTime"] = provider.ResponseTime,
            ["createdAt"] = new BsonDateTime(provider.CreatedAt),
            ["updatedAt"] = new BsonDateTime(provider.UpdatedAt)
        };
        if (provider.CoverUrl is { } cover) document["coverUrl"] = cover;
        return document;
    }

    internal static Provider Map(BsonDocument document)
    {
        var rating = document.GetValue("rating", new BsonDocument()).AsBsonDocument;
        return new Provider
        {
            Id = document["_id"].AsString,
            UserId = document["userId"].AsString,
            BusinessName = document["businessName"].AsString,
            Category = document["category"].AsString,
            Description = document["description"].AsString,
            Pricing = document.GetValue("pricing", "per_event").AsString,
            ResponseTime = document.GetValue("responseTime", string.Empty).AsString,
            Zones = document.GetValue("zones", new BsonArray()).AsBsonArray.Select(zone => zone.AsString).ToArray(),
            Packages = document.GetValue("packages", new BsonArray()).AsBsonArray.Select(item => item.AsBsonDocument).Select(package => new ProviderPackage(
                package.GetValue("id", string.Empty).AsString,
                package.GetValue("name", string.Empty).AsString,
                package.GetValue("price", BsonDecimal128.Create(0m)).ToDecimal(),
                package.GetValue("includes", string.Empty) switch
                {
                    BsonArray items => string.Join(", ", items.Select(value => value.AsString)),
                    var value => value.AsString
                })).ToArray(),
            Gallery = document.GetValue("gallery", new BsonArray()).AsBsonArray.Select(item => item.AsBsonDocument)
                .Select(photo => new ProviderPhoto(photo["url"].AsString, photo["order"].ToInt32())).OrderBy(photo => photo.Order).ToArray(),
            RatingAverage = rating.GetValue("average", 0.0).ToDouble(),
            RatingCount = rating.GetValue("count", 0).ToInt32(),
            Status = document["status"].AsString,
            CreatedAt = document["createdAt"].ToUniversalTime(),
            UpdatedAt = document["updatedAt"].ToUniversalTime()
        };
    }
}

public sealed class MongoGigRepository(IMongoDatabase database) : IGigRepository
{
    private readonly IMongoCollection<BsonDocument> gigs = database.GetCollection<BsonDocument>("gigs");

    public async Task<IReadOnlyList<Gig>> ListAsync(string providerId, PageRequest? page = null, CancellationToken cancellationToken = default)
    {
        page ??= PageRequest.First;
        var documents = await gigs.Find(Builders<BsonDocument>.Filter.Eq("providerId", providerId))
            .Sort(Builders<BsonDocument>.Sort.Ascending("date").Ascending("start").Ascending("_id"))
            .Skip(page.Skip)
            .Limit(page.Fetch)
            .ToListAsync(cancellationToken);
        return documents.Select(Map).ToArray();
    }

    public async Task<IReadOnlyList<Gig>> ListBetweenAsync(string providerId, string fromDate, string toDate, CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("providerId", providerId),
            Builders<BsonDocument>.Filter.Gte("date", fromDate),
            Builders<BsonDocument>.Filter.Lte("date", toDate));
        var documents = await gigs.Find(filter).Limit(500).ToListAsync(cancellationToken);
        return documents.Select(Map).ToArray();
    }

    public async Task<Gig?> FindAsync(string id, string providerId, CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.And(Builders<BsonDocument>.Filter.Eq("_id", id), Builders<BsonDocument>.Filter.Eq("providerId", providerId));
        var document = await gigs.Find(filter).FirstOrDefaultAsync(cancellationToken);
        return document is null ? null : Map(document);
    }

    public Task AddAsync(Gig gig, CancellationToken cancellationToken = default) =>
        gigs.InsertOneAsync(ToDocument(gig), cancellationToken: cancellationToken);

    public Task UpdateAsync(Gig gig, CancellationToken cancellationToken = default) =>
        gigs.ReplaceOneAsync(
            Builders<BsonDocument>.Filter.And(Builders<BsonDocument>.Filter.Eq("_id", gig.Id), Builders<BsonDocument>.Filter.Eq("providerId", gig.ProviderId)),
            ToDocument(gig),
            cancellationToken: cancellationToken);

    public async Task<bool> DeleteAsync(string id, string providerId, CancellationToken cancellationToken = default) =>
        (await gigs.DeleteOneAsync(
            Builders<BsonDocument>.Filter.And(Builders<BsonDocument>.Filter.Eq("_id", id), Builders<BsonDocument>.Filter.Eq("providerId", providerId)),
            cancellationToken)).DeletedCount == 1;

    internal static BsonDocument ToDocument(Gig gig)
    {
        var document = new BsonDocument
        {
            ["_id"] = gig.Id,
            ["providerId"] = gig.ProviderId,
            ["eventName"] = gig.EventName,
            ["clientName"] = gig.ClientName,
            ["place"] = gig.Place,
            ["date"] = gig.Date,
            ["start"] = gig.Start,
            ["end"] = gig.End
        };
        if (gig.Amount is { } amount) document["amount"] = new BsonDecimal128(amount);
        if (gig.QuoteId is { } quoteId) document["quoteId"] = quoteId;
        return document;
    }

    internal static Gig Map(BsonDocument document) => new()
    {
        Id = document["_id"].AsString,
        ProviderId = document["providerId"].AsString,
        EventName = document["eventName"].AsString,
        ClientName = document["clientName"].AsString,
        Place = document["place"].AsString,
        Date = document["date"].AsString,
        Start = document["start"].AsString,
        End = document["end"].AsString,
        Amount = document.TryGetValue("amount", out var amount) && !amount.IsBsonNull ? amount.ToDecimal() : null,
        QuoteId = document.TryGetValue("quoteId", out var quoteId) && quoteId.IsString ? quoteId.AsString : null
    };
}

public sealed class MongoReviewRepository(IMongoClient client, IMongoDatabase database, ICacheService cache) : IReviewRepository
{
    private readonly IMongoCollection<BsonDocument> reviews = database.GetCollection<BsonDocument>("reviews");
    private readonly IMongoCollection<BsonDocument> venues = database.GetCollection<BsonDocument>("venues");

    public async Task<IReadOnlyList<PublicReview>> ListAsync(string targetType, string targetId, PageRequest? page = null, CancellationToken cancellationToken = default)
    {
        page ??= PageRequest.First;
        var filter = Builders<BsonDocument>.Filter.And(Builders<BsonDocument>.Filter.Eq("targetType", targetType), Builders<BsonDocument>.Filter.Eq("targetId", targetId));
        var documents = await reviews.Find(filter)
            .Sort(Builders<BsonDocument>.Sort.Descending("createdAt").Ascending("_id"))
            .Skip(page.Skip)
            .Limit(page.Fetch)
            .ToListAsync(cancellationToken);
        return documents.Select(MapPublic).ToArray();
    }

    public async Task<ReviewRecord?> FindByIdAsync(string reviewId, CancellationToken cancellationToken = default)
    {
        var document = await reviews.Find(Builders<BsonDocument>.Filter.Eq("_id", reviewId)).FirstOrDefaultAsync(cancellationToken);
        return document is null ? null : MapReview(document);
    }

    public async Task<ReviewCreateResult> CreateVenueReviewAsync(ReviewRecord review, CancellationToken cancellationToken = default)
    {
        string? ownerId = null;
        try
        {
            using var session = await client.StartSessionAsync(cancellationToken: cancellationToken);
            var result = await session.WithTransactionAsync(async (transaction, token) =>
            {
                var venueFilter = Builders<BsonDocument>.Filter.Eq("_id", review.TargetId);
                var venue = await venues.Find(transaction, venueFilter).FirstOrDefaultAsync(token);
                if (venue is null) return ReviewCreateResult.VenueNotFound;

                ownerId = venue.GetValue("ownerId", string.Empty).AsString;
                await reviews.InsertOneAsync(transaction, ToDocument(review), cancellationToken: token);

                var rating = venue.GetValue("rating", new BsonDocument()).AsBsonDocument;
                var currentCount = rating.GetValue("count", 0).ToInt32();
                var currentAverage = rating.GetValue("average", 0m).ToDecimal();
                var nextCount = currentCount + 1;
                var nextAverage = ((currentAverage * currentCount) + review.Stars) / nextCount;
                var update = Builders<BsonDocument>.Update
                    .Set("rating.average", new BsonDecimal128(nextAverage))
                    .Set("rating.count", nextCount)
                    .Set("updatedAt", new BsonDateTime(review.CreatedAt));
                var updated = await venues.UpdateOneAsync(transaction, venueFilter, update, cancellationToken: token);
                if (updated.MatchedCount != 1) throw new InvalidOperationException("Venue disappeared while saving its review.");
                return ReviewCreateResult.Created;
            }, cancellationToken: cancellationToken);

            if (result == ReviewCreateResult.Created && !string.IsNullOrWhiteSpace(ownerId))
            {
                await CachedVenueRepository.InvalidateOwnerAsync(cache, ownerId, [review.TargetId], cancellationToken);
            }
            return result;
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            return ReviewCreateResult.Duplicate;
        }
    }

    public async Task<ReviewRecord?> SetReplyAsync(string reviewId, string targetType, string targetId, ReviewReply reply, CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("_id", reviewId),
            Builders<BsonDocument>.Filter.Eq("targetType", targetType),
            Builders<BsonDocument>.Filter.Eq("targetId", targetId));
        var update = Builders<BsonDocument>.Update.Set("reply", new BsonDocument
        {
            ["text"] = reply.Text,
            ["at"] = new BsonDateTime(reply.At)
        });
        var options = new FindOneAndUpdateOptions<BsonDocument> { ReturnDocument = ReturnDocument.After };
        var document = await reviews.FindOneAndUpdateAsync(filter, update, options, cancellationToken);
        return document is null ? null : MapReview(document);
    }

    public async Task<ReviewRecord?> UpdateByAuthorAsync(string reviewId, string authorId, int stars, string text, CancellationToken cancellationToken = default)
    {
        string? ownerId = null;
        using var session = await client.StartSessionAsync(cancellationToken: cancellationToken);
        var updated = await session.WithTransactionAsync<ReviewRecord?>(async (transaction, token) =>
        {
            var update = Builders<BsonDocument>.Update.Set("stars", stars).Set("text", text);
            var options = new FindOneAndUpdateOptions<BsonDocument> { ReturnDocument = ReturnDocument.After };
            var document = await reviews.FindOneAndUpdateAsync(transaction, AuthorFilter(reviewId, authorId), update, options, token);
            if (document is null) return null;
            var review = MapReview(document);
            if (review.TargetType == "venue") ownerId = await RecalculateVenueAsync(transaction, review.TargetId, token);
            return review;
        }, cancellationToken: cancellationToken);

        if (updated is not null && !string.IsNullOrWhiteSpace(ownerId))
        {
            await CachedVenueRepository.InvalidateOwnerAsync(cache, ownerId, [updated.TargetId], cancellationToken);
        }
        return updated;
    }

    public async Task<bool> DeleteByAuthorAsync(string reviewId, string authorId, CancellationToken cancellationToken = default)
    {
        string? ownerId = null;
        string? venueId = null;
        using var session = await client.StartSessionAsync(cancellationToken: cancellationToken);
        var deleted = await session.WithTransactionAsync(async (transaction, token) =>
        {
            var document = await reviews.FindOneAndDeleteAsync(transaction, AuthorFilter(reviewId, authorId), cancellationToken: token);
            if (document is null) return false;
            var review = MapReview(document);
            if (review.TargetType == "venue")
            {
                venueId = review.TargetId;
                ownerId = await RecalculateVenueAsync(transaction, review.TargetId, token);
            }
            return true;
        }, cancellationToken: cancellationToken);

        if (deleted && venueId is not null && !string.IsNullOrWhiteSpace(ownerId))
        {
            await CachedVenueRepository.InvalidateOwnerAsync(cache, ownerId, [venueId], cancellationToken);
        }
        return deleted;
    }

    private static FilterDefinition<BsonDocument> AuthorFilter(string reviewId, string authorId) => Builders<BsonDocument>.Filter.And(
        Builders<BsonDocument>.Filter.Eq("_id", reviewId),
        Builders<BsonDocument>.Filter.Eq("authorId", authorId));

    // Recalcula el promedio desde las reseñas que quedan: no depende de un rating previo que pudo desfasarse.
    private async Task<string?> RecalculateVenueAsync(IClientSessionHandle transaction, string venueId, CancellationToken cancellationToken)
    {
        var filter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("targetType", "venue"),
            Builders<BsonDocument>.Filter.Eq("targetId", venueId));
        var stars = await reviews.Find(transaction, filter)
            .Project(Builders<BsonDocument>.Projection.Include("stars"))
            .ToListAsync(cancellationToken);
        var count = stars.Count;
        var average = count == 0 ? 0m : stars.Sum(document => document.GetValue("stars", 0).ToInt32()) / (decimal)count;
        var update = Builders<BsonDocument>.Update
            .Set("rating.average", new BsonDecimal128(average))
            .Set("rating.count", count)
            .Set("updatedAt", new BsonDateTime(DateTime.UtcNow));
        var options = new FindOneAndUpdateOptions<BsonDocument> { ReturnDocument = ReturnDocument.After };
        var venue = await venues.FindOneAndUpdateAsync(transaction, Builders<BsonDocument>.Filter.Eq("_id", venueId), update, options, cancellationToken);
        return venue?.GetValue("ownerId", string.Empty).AsString;
    }

    private static BsonDocument ToDocument(ReviewRecord review)
    {
        var document = new BsonDocument
        {
            ["_id"] = review.Id,
            ["targetType"] = review.TargetType,
            ["targetId"] = review.TargetId,
            ["authorId"] = review.AuthorId,
            ["authorName"] = review.AuthorName,
            ["stars"] = review.Stars,
            ["text"] = review.Text,
            ["createdAt"] = new BsonDateTime(review.CreatedAt)
        };
        if (review.BookingId is not null) document["bookingId"] = review.BookingId;
        return document;
    }

    private static PublicReview MapPublic(BsonDocument document)
    {
        var review = MapReview(document);
        return new PublicReview(review.Id, review.AuthorName, review.Stars, review.Text, review.CreatedAt, review.Reply?.Text, review.Reply?.At, review.AuthorId);
    }

    private static ReviewRecord MapReview(BsonDocument document)
    {
        var replyDocument = document.TryGetValue("reply", out var value) && value.IsBsonDocument ? value.AsBsonDocument : null;
        var reply = replyDocument is null
            ? null
            : new ReviewReply(replyDocument.GetValue("text", string.Empty).AsString, replyDocument.GetValue("at", BsonNull.Value).ToUniversalTime());
        return new ReviewRecord(
            document.GetValue("_id", string.Empty).AsString,
            document.GetValue("targetType", string.Empty).AsString,
            document.GetValue("targetId", string.Empty).AsString,
            document.GetValue("authorId", string.Empty).AsString,
            document.GetValue("authorName", string.Empty).AsString,
            document.GetValue("stars", 0).ToInt32(),
            document.GetValue("text", string.Empty).AsString,
            document.TryGetValue("bookingId", out var bookingId) && bookingId.IsString ? bookingId.AsString : null,
            document.GetValue("createdAt", new BsonDateTime(DateTime.UnixEpoch)).ToUniversalTime(),
            reply);
    }
}
