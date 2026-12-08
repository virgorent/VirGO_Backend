using System.Security.Cryptography;
using System.Text;
using VirGo.Application.Abstractions;
using VirGo.Application.Common;
using VirGo.Application.Marketplace;
using VirGo.Domain.Marketplace;

namespace VirGo.Infrastructure.Caching;

public sealed class CachedVenueRepository(IVenueRepository inner, ICacheService cache) : IVenueRepository
{
    private static readonly TimeSpan ListTimeToLive = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan DetailTimeToLive = TimeSpan.FromSeconds(60);

    // Las listas del catálogo dependen de la zona y la categoría, y sus llaves son hashes que no se pueden
    // buscar para borrarlas. Por eso cada llave lleva la versión del catálogo: al cambiar un salón se borra
    // la versión, la siguiente lectura crea otra y las listas viejas quedan sin uso hasta que vencen (30 s).
    private static readonly TimeSpan CatalogVersionTimeToLive = TimeSpan.FromDays(1);

    public const string CatalogVersionKey = "cache:venues:version";

    public async Task<IReadOnlyList<Venue>> ListPublishedAsync(
        string? zone,
        string? category,
        PageRequest? page = null,
        CancellationToken cancellationToken = default)
    {
        page ??= PageRequest.First;
        var version = await CatalogVersionAsync(cancellationToken);
        var venues = await cache.GetOrCreateAsync(
            ListKey(zone, category, version, page.Key),
            async token => (await inner.ListPublishedAsync(zone, category, page, token)).ToArray(),
            ListTimeToLive,
            cancellationToken);
        return venues;
    }

    // Spec 111 (ADR-111-3): las búsquedas por cercanía no se guardan en caché para no almacenar ubicaciones.
    public Task<IReadOnlyList<NearbyVenue>> ListNearbyAsync(GeoQuery near, string? zone, string? category, PageRequest? page = null, CancellationToken cancellationToken = default) =>
        inner.ListNearbyAsync(near, zone, category, page, cancellationToken);

    public async Task<Venue?> FindPublishedAsync(string id, CancellationToken cancellationToken = default)
    {
        var entry = await cache.GetOrCreateAsync(
            DetailKey(id),
            async token => new VenueEntry(await inner.FindPublishedAsync(id, token)),
            DetailTimeToLive,
            cancellationToken);
        return entry.Venue;
    }

    public async Task<IReadOnlyList<Venue>> ListOwnedAsync(string ownerId, CancellationToken cancellationToken = default)
    {
        var venues = await cache.GetOrCreateAsync(
            OwnedKey(ownerId),
            async token => (await inner.ListOwnedAsync(ownerId, token)).ToArray(),
            ListTimeToLive,
            cancellationToken);
        return venues;
    }

    public async Task<Venue> CreateAsync(CreateVenueCommand command, CancellationToken cancellationToken = default)
    {
        var venue = await inner.CreateAsync(command, cancellationToken);
        await cache.RemoveAsync(OwnedKey(command.OwnerId), cancellationToken);
        return venue;
    }

    public async Task<Venue?> UpdateAsync(PatchVenueCommand command, CancellationToken cancellationToken = default)
    {
        var venue = await inner.UpdateAsync(command, cancellationToken);
        if (venue is not null)
        {
            await cache.RemoveAsync(OwnedKey(command.OwnerId), cancellationToken);
            await cache.RemoveAsync(DetailKey(venue.Id), cancellationToken);
            await cache.RemoveAsync(CatalogVersionKey, cancellationToken);
        }

        return venue;
    }

    public async Task<Venue?> PublishAsync(string venueId, string ownerId, CancellationToken cancellationToken = default)
    {
        var venue = await inner.PublishAsync(venueId, ownerId, cancellationToken);
        if (venue is not null)
        {
            await cache.RemoveAsync(OwnedKey(ownerId), cancellationToken);
            await cache.RemoveAsync(DetailKey(venue.Id), cancellationToken);
            await cache.RemoveAsync(CatalogVersionKey, cancellationToken);
        }

        return venue;
    }

    public async Task<VenueDeletionResult> DeleteAsync(string venueId, string ownerId, string todayMexico, DateTime now, CancellationToken cancellationToken = default)
    {
        var result = await inner.DeleteAsync(venueId, ownerId, todayMexico, now, cancellationToken);
        if (result == VenueDeletionResult.Deleted)
            await InvalidateOwnerAsync(cache, ownerId, [venueId], cancellationToken);
        return result;
    }

    public async Task<VenueUnpublishResult> UnpublishAsync(string venueId, string ownerId, DateTime now, CancellationToken cancellationToken = default)
    {
        var result = await inner.UnpublishAsync(venueId, ownerId, now, cancellationToken);
        if (result == VenueUnpublishResult.Unpublished)
            await InvalidateOwnerAsync(cache, ownerId, [venueId], cancellationToken);
        return result;
    }

    /// <summary>Quita del caché los salones de un dueño que ya no existen (borrado de cuenta, spec 018).</summary>
    public static async Task InvalidateOwnerAsync(ICacheService cache, string ownerId, IReadOnlyCollection<string> venueIds, CancellationToken cancellationToken)
    {
        if (venueIds.Count == 0) return;
        await cache.RemoveAsync(OwnedKey(ownerId), cancellationToken);
        foreach (var venueId in venueIds) await cache.RemoveAsync(DetailKey(venueId), cancellationToken);
        await cache.RemoveAsync(CatalogVersionKey, cancellationToken);
    }

    public static string ListKey(string? zone, string? category, string version = "", string page = "") =>
        $"cache:venues:{Hash($"{version}\u001f{zone}\u001f{category}\u001f{page}")}";

    public static string DetailKey(string id) => $"cache:venue:{Hash(id)}";

    public static string OwnedKey(string ownerId) => $"cache:venues:owner:{Hash(ownerId)}";

    private Task<string> CatalogVersionAsync(CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(
            CatalogVersionKey,
            _ => Task.FromResult(Guid.NewGuid().ToString("N")),
            CatalogVersionTimeToLive,
            cancellationToken);

    // Las llaves se derivan con un hash para que un filtro enviado por el cliente no controle la llave de Redis.
    private static string Hash(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private sealed record VenueEntry(Venue? Venue);
}
