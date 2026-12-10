using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VirGo.Api.Dto;
using VirGo.Api.Paging;
using VirGo.Application.Common;
using VirGo.Application.Marketplace;
using VirGo.Application.Providers;

namespace VirGo.Api.Controllers;

[ApiController]
[Route("api/v1/venues/{venueId}/reviews")]
public sealed class VenueReviewsController(IVenueRepository venues, IReviewReader reviews) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List(
        string venueId,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(venueId, out var parsedVenueId)) return Problem(statusCode: StatusCodes.Status404NotFound, title: "El salón no existe.");
        var errors = PageQuery.TryCreate(page, pageSize, out var pageRequest);
        if (errors.Count > 0) return ValidationProblem(errors);

        var venue = await venues.FindPublishedAsync(parsedVenueId.ToString("D"), cancellationToken);
        if (venue is null) return Problem(statusCode: StatusCodes.Status404NotFound, title: "El salón no existe.");

        var paged = PagedList.From(await reviews.ListAsync("venue", venue.Id, pageRequest, cancellationToken), pageRequest);
        return Ok(new
        {
            rating = venue.RatingAverage,
            count = venue.RatingCount,
            data = paged.Items.Select(review => ToResponse(review, User.FindFirstValue("sub"))),
            page = PageQuery.Meta(paged)
        });
    }

    // `076` RF-03: `mine` marca las reseñas de quien consulta con sesión, sin exponer el id del autor.
    private static ReviewResponse ToResponse(Domain.Providers.PublicReview review, string? viewerId) => new(
        review.Id,
        review.AuthorName,
        review.Stars,
        review.Text,
        review.CreatedAt,
        review.ReplyText is null || review.ReplyAt is null
            ? null
            : new ReviewReplyResponse(review.ReplyText, review.ReplyAt.Value),
        !string.IsNullOrWhiteSpace(viewerId) && review.AuthorId == viewerId);

    private ObjectResult ValidationProblem(Dictionary<string, string[]> errors)
    {
        var problem = new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "La solicitud tiene datos inválidos.",
            Instance = Request.Path
        };
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status400BadRequest,
            ContentTypes = ["application/problem+json"]
        };
    }
}
