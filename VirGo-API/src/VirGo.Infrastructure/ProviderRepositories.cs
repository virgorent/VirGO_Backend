using MongoDB.Bson;
using MongoDB.Driver;
using VirGo.Application.Common;
using VirGo.Application.Providers;
using VirGo.Domain.Providers;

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
}

public sealed class InMemoryReviewReader : IReviewReader
{
    public Task<IReadOnlyList<PublicReview>> ListAsync(string targetType, string targetId, PageRequest? page = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<PublicReview>>([]);
    }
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

public sealed class MongoReviewReader(IMongoDatabase database) : IReviewReader
{
    private readonly IMongoCollection<BsonDocument> reviews = database.GetCollection<BsonDocument>("reviews");

    public async Task<IReadOnlyList<PublicReview>> ListAsync(string targetType, string targetId, PageRequest? page = null, CancellationToken cancellationToken = default)
    {
        page ??= PageRequest.First;
        var filter = Builders<BsonDocument>.Filter.And(Builders<BsonDocument>.Filter.Eq("targetType", targetType), Builders<BsonDocument>.Filter.Eq("targetId", targetId));
        var documents = await reviews.Find(filter)
            .Sort(Builders<BsonDocument>.Sort.Descending("createdAt").Ascending("_id"))
            .Skip(page.Skip)
            .Limit(page.Fetch)
            .ToListAsync(cancellationToken);
        return documents.Select(document =>
        {
            var reply = document.TryGetValue("reply", out var value) && value.IsBsonDocument ? value.AsBsonDocument : null;
            return new PublicReview(
                document["_id"].AsString,
                document.GetValue("authorName", string.Empty).AsString,
                document.GetValue("stars", 0).ToInt32(),
                document.GetValue("text", string.Empty).AsString,
                document["createdAt"].ToUniversalTime(),
                reply?.GetValue("text", string.Empty).AsString,
                reply is not null && reply.TryGetValue("at", out var at) && at.IsValidDateTime ? at.ToUniversalTime() : null);
        }).ToArray();
    }
}
