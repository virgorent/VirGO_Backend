using VirGo.Application.Common;
using VirGo.Domain.Providers;

namespace VirGo.Application.Providers;

/// <summary>Filtros del catálogo (RF-02 de 034). El precio se compara con los paquetes; <c>Query</c> busca en nombre y descripción.</summary>
public sealed record ProviderFilter(string? Category = null, string? Zone = null, decimal? MinPrice = null, decimal? MaxPrice = null, double? MinRating = null, string? Query = null)
{
    public bool Matches(Provider provider) =>
        (Category is null || provider.Category == Category)
        && (Zone is null || provider.Zones.Contains(Zone, StringComparer.Ordinal))
        && (MinPrice is null && MaxPrice is null || provider.Packages.Any(package => (MinPrice is null || package.Price >= MinPrice) && (MaxPrice is null || package.Price <= MaxPrice)))
        && (MinRating is null || provider.RatingAverage >= MinRating)
        && (Query is null || provider.BusinessName.Contains(Query, StringComparison.OrdinalIgnoreCase) || provider.Description.Contains(Query, StringComparison.OrdinalIgnoreCase));
}

public interface IProviderRepository
{
    Task<IReadOnlyList<Provider>> ListPublishedAsync(ProviderFilter filter, PageRequest? page = null, CancellationToken cancellationToken = default);

    Task<Provider?> FindPublishedAsync(string id, CancellationToken cancellationToken = default);

    Task<Provider?> FindByUserAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Devuelve false si el usuario ya tiene un perfil (RF-03 de 037).</summary>
    Task<bool> CreateAsync(Provider provider, CancellationToken cancellationToken = default);

    Task UpdateAsync(Provider provider, CancellationToken cancellationToken = default);
}

public interface IGigRepository
{
    /// <summary>Agenda del proveedor ordenada por fecha y hora de inicio.</summary>
    Task<IReadOnlyList<Gig>> ListAsync(string providerId, PageRequest? page = null, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Gig>> ListBetweenAsync(string providerId, string fromDate, string toDate, CancellationToken cancellationToken = default);

    Task<Gig?> FindAsync(string id, string providerId, CancellationToken cancellationToken = default);

    Task AddAsync(Gig gig, CancellationToken cancellationToken = default);

    Task UpdateAsync(Gig gig, CancellationToken cancellationToken = default);

    /// <summary>`042`: borra un servicio de la agenda propia; devuelve false si no existe o es ajeno.</summary>
    Task<bool> DeleteAsync(string id, string providerId, CancellationToken cancellationToken = default);
}

public interface IReviewReader
{
    Task<IReadOnlyList<PublicReview>> ListAsync(string targetType, string targetId, PageRequest? page = null, CancellationToken cancellationToken = default);
}

public static class ProviderCatalog
{
    public static readonly string[] Categories = ["Catering", "Música", "Fotografía", "Decoración", "Mobiliario"];
    public static readonly string[] Pricing = ["per_person", "per_event"];
    public static readonly string[] Statuses = ["draft", "published"];
}
