using VirGo.Domain.Marketplace;

namespace VirGo.Api.Dto;

public sealed record CreateFavoriteRequest(
    string? TargetType,
    string? TargetId,
    string? Name = null,
    string? PhotoUrl = null,
    decimal? Rating = null);

public sealed record FavoriteResponse(
    string TargetType,
    string TargetId,
    string? Name,
    string? PhotoUrl,
    decimal Rating)
{
    public static FavoriteResponse From(Favorite favorite) => new(
        favorite.TargetType,
        favorite.TargetId,
        favorite.Name,
        favorite.PhotoUrl,
        favorite.Rating);
}
