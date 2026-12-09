namespace VirGo.Domain.Providers;

/// <summary>Perfil de proveedor (colección <c>providers</c>, specs 034–038). Un usuario tiene un solo perfil.</summary>
public sealed class Provider
{
    public required string Id { get; init; }
    public required string UserId { get; init; }
    public required string BusinessName { get; init; }
    public required string Category { get; init; }
    public required string Description { get; init; }
    public required string Pricing { get; init; }
    public required string ResponseTime { get; init; }
    public required string[] Zones { get; init; }
    public required ProviderPackage[] Packages { get; init; }
    public required ProviderPhoto[] Gallery { get; init; }
    public double RatingAverage { get; init; }
    public int RatingCount { get; init; }
    public required string Status { get; init; }
    public required DateTime CreatedAt { get; init; }
    public required DateTime UpdatedAt { get; init; }

    /// <summary>La portada es la foto de la galería con el menor <c>order</c>.</summary>
    public string? CoverUrl => Gallery.OrderBy(photo => photo.Order).Select(photo => photo.Url).FirstOrDefault();
}

public sealed record ProviderPackage(string Id, string Name, decimal Price, string Includes);

public sealed record ProviderPhoto(string Url, int Order);

/// <summary>Servicio en la agenda del proveedor (colección <c>gigs</c>, specs 039–041).</summary>
public sealed class Gig
{
    public required string Id { get; init; }
    public required string ProviderId { get; init; }
    public required string EventName { get; init; }
    public required string ClientName { get; init; }
    public required string Place { get; init; }
    public required string Date { get; init; }
    public required string Start { get; init; }
    public required string End { get; init; }
    public decimal? Amount { get; init; }
    public string? QuoteId { get; init; }
}

/// <summary>Reseña pública (colección <c>reviews</c>); aquí solo se lee.</summary>
public sealed record PublicReview(string Id, string AuthorName, int Stars, string Text, DateTime CreatedAt, string? ReplyText, DateTime? ReplyAt, string? AuthorId = null);
