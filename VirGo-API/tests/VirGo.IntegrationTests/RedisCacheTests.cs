using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VirGo.Application.Common;
using VirGo.Application.Marketplace;
using VirGo.Domain.Marketplace;
using VirGo.Infrastructure.Caching;

namespace VirGo.IntegrationTests;

/// <summary>
/// Pruebas contra un Redis real por TLS (spec 098, CA-04). Corren solo si la variable de entorno
/// <c>VIRGO_TEST_REDIS</c> trae una cadena de conexión de StackExchange.Redis; sin ella se omiten.
/// Cada corrida usa su propio prefijo y borra lo que escribe.
/// </summary>
public sealed class RedisCacheTests : IDisposable
{
    private const string ConnectionVariable = "VIRGO_TEST_REDIS";

    private static readonly string[] WrittenKeys =
        [CachedVenueRepository.CatalogVersionKey, CachedVenueRepository.OwnedKey("o1"), CachedVenueRepository.DetailKey("v1")];

    private static readonly string[] SampleNames = ["Casa Oliva", "Jardín Sol"];

    private readonly RedisCache redis;

    public RedisCacheTests()
    {
        var connection = Environment.GetEnvironmentVariable(ConnectionVariable) ?? "localhost:6379";
        var options = StackExchange.Redis.ConfigurationOptions.Parse(connection);
        options.AbortOnConnectFail = false;
        options.ConnectTimeout = 5000;
        redis = new RedisCache(Options.Create(new RedisCacheOptions
        {
            ConfigurationOptions = options,
            InstanceName = $"virgo-test:{Guid.NewGuid():N}:"
        }));
    }

    [RedisFact]
    public async Task SecondCatalogReadComesFromRedis()
    {
        var inner = new CountingVenues();
        var repository = Repository(inner);

        await repository.ListPublishedAsync("Centro", null);
        await repository.ListPublishedAsync("Centro", null);

        Assert.Equal(1, inner.ListCalls);
    }

    [RedisFact]
    public async Task EditingAVenueRefreshesTheCatalogInRedis()
    {
        var inner = new CountingVenues();
        var repository = Repository(inner);
        await repository.ListPublishedAsync("Centro", "Jardin");

        await repository.PublishAsync("v1", "o1");
        await repository.ListPublishedAsync("Centro", "Jardin");

        Assert.Equal(2, inner.ListCalls);
    }

    [RedisFact]
    public async Task ValuesSurviveTheRoundTripThroughRedis()
    {
        var service = Service();

        await service.GetOrCreateAsync("roundtrip", _ => Task.FromResult(SampleNames), TimeSpan.FromMinutes(1));
        var cached = await service.GetOrCreateAsync("roundtrip", _ => Task.FromResult(Array.Empty<string>()), TimeSpan.FromMinutes(1));

        Assert.Equal(SampleNames, cached);
        await service.RemoveAsync("roundtrip");
    }

    public void Dispose()
    {
        foreach (var key in WrittenKeys)
        {
            try
            {
                redis.Remove(key);
            }
            catch (StackExchange.Redis.RedisException)
            {
                // Sin Redis no hay nada que limpiar.
            }
        }

        redis.Dispose();
    }

    private DistributedCacheService Service() => new(redis, NullLogger<DistributedCacheService>.Instance);

    private CachedVenueRepository Repository(IVenueRepository inner) => new(inner, Service());

    private sealed class RedisFactAttribute : FactAttribute
    {
        public RedisFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
            {
                Skip = $"Sin Redis real: define {ConnectionVariable} para correr esta prueba.";
            }
        }
    }

    private sealed class CountingVenues : IVenueRepository
    {
        public int ListCalls { get; private set; }

        public Task<IReadOnlyList<NearbyVenue>> ListNearbyAsync(GeoQuery near, string? zone, string? category, PageRequest? page = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<NearbyVenue>>([]);

        public Task<IReadOnlyList<Venue>> ListPublishedAsync(string? zone, string? category, PageRequest? page = null, CancellationToken cancellationToken = default)
        {
            ListCalls++;
            return Task.FromResult<IReadOnlyList<Venue>>([]);
        }

        public Task<Venue?> FindPublishedAsync(string id, CancellationToken cancellationToken = default) => Task.FromResult<Venue?>(null);

        public Task<IReadOnlyList<Venue>> ListOwnedAsync(string ownerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Venue>>([]);

        public Task<Venue> CreateAsync(CreateVenueCommand command, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Venue?> UpdateAsync(PatchVenueCommand command, CancellationToken cancellationToken = default) =>
            Task.FromResult<Venue?>(null);

        public Task<Venue?> PublishAsync(string venueId, string ownerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Venue?>(new Venue
            {
                Id = venueId, OwnerId = ownerId, Name = "Casa Oliva", ShortName = "C. Oliva", Description = "Salón", Address = "Centro",
                Zone = "Centro", Capacity = 100, BasePrice = 45000m, PriceUnit = "day", MinimumHours = 4, Categories = ["Jardin"],
                Amenities = [], Photos = [], Status = "published", RatingAverage = 0m, RatingCount = 0
            });
    }
}
