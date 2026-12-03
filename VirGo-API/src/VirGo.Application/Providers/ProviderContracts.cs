using VirGo.Application.Common;
using VirGo.Domain.Providers;

namespace VirGo.Application.Providers;

public interface IProviderRepository
{
    Task<IReadOnlyList<Provider>> ListPublishedAsync(string? category, string? zone, PageRequest? page = null, CancellationToken cancellationToken = default);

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
