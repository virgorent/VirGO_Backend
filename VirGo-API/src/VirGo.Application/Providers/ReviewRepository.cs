using VirGo.Application.Common;
using VirGo.Domain.Providers;

namespace VirGo.Application.Providers;

public enum ReviewCreateResult
{
    Created,
    Duplicate,
    VenueNotFound
}

public interface IReviewRepository : IReviewReader
{
    Task<ReviewRecord?> FindByIdAsync(string reviewId, CancellationToken cancellationToken = default);

    /// <summary>Inserta una reseña de salón y actualiza su rating en una única operación consistente.</summary>
    Task<ReviewCreateResult> CreateVenueReviewAsync(ReviewRecord review, CancellationToken cancellationToken = default);

    /// <summary>Crea o reemplaza la respuesta solo si id y target coinciden.</summary>
    Task<ReviewRecord?> SetReplyAsync(
        string reviewId,
        string targetType,
        string targetId,
        ReviewReply reply,
        CancellationToken cancellationToken = default);
}
