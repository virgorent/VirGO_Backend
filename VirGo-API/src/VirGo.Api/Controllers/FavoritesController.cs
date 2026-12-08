using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VirGo.Api.Dto;
using VirGo.Api.Paging;
using VirGo.Application.Abstractions;
using VirGo.Application.Common;
using VirGo.Application.Marketplace;
using VirGo.Domain.Marketplace;

namespace VirGo.Api.Controllers;

[ApiController]
[Authorize(Roles = "client")]
[Route("api/v1/favorites")]
public sealed class FavoritesController(
    IFavoriteRepository favorites,
    IVenueRepository venues,
    IFavoriteProviderLookup providers,
    IClock clock) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var errors = PageQuery.TryCreate(page, pageSize, out var request);
        if (errors.Count > 0) return ValidationProblem(errors);

        var result = PagedList.From(await favorites.ListAsync(userId, request, cancellationToken), request);
        return Ok(new { data = result.Items.Select(FavoriteResponse.From), page = PageQuery.Meta(result) });
    }

    [HttpPost]
    public async Task<IActionResult> Add(CreateFavoriteRequest? request, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (request is null)
        {
            errors["request"] = ["El cuerpo es obligatorio."];
            return ValidationProblem(errors);
        }

        if (request.TargetType is not ("venue" or "provider")) errors["targetType"] = ["Debe ser venue o provider."];
        if (!Guid.TryParse(request.TargetId, out var targetGuid)) errors["targetId"] = ["Debe ser un UUID válido."];
        if (request.Name?.Length > 100) errors["name"] = ["No puede exceder 100 caracteres."];
        if (request.PhotoUrl?.Length > 500) errors["photoUrl"] = ["No puede exceder 500 caracteres."];
        if (request.Rating is < 0 or > 5) errors["rating"] = ["Debe estar entre 0 y 5."];
        if (errors.Count > 0) return ValidationProblem(errors);

        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var targetId = targetGuid.ToString("D");
        FavoriteTarget? target;
        if (request.TargetType == "venue")
        {
            var venue = await venues.FindPublishedAsync(targetId, cancellationToken);
            target = venue is null ? null : new FavoriteTarget(venue.Name, venue.Photos.FirstOrDefault(), venue.RatingAverage);
        }
        else
        {
            target = await providers.FindPublishedAsync(targetId, cancellationToken);
        }

        if (target is null) return Problem(statusCode: StatusCodes.Status404NotFound, title: "El destino publicado no existe.");

        var favorite = new Favorite
        {
            Id = Guid.NewGuid().ToString("D"),
            UserId = userId,
            TargetType = request.TargetType!,
            TargetId = targetId,
            Name = target.Name,
            PhotoUrl = target.PhotoUrl ?? string.Empty,
            Rating = target.Rating,
            CreatedAt = clock.UtcNow
        };
        var created = await favorites.AddAsync(favorite, cancellationToken);
        return created is null
            ? Problem(statusCode: StatusCodes.Status409Conflict, title: "El favorito ya existe.")
            : Created("/api/v1/favorites", FavoriteResponse.From(created));
    }

    [HttpDelete("{targetType}/{targetId}")]
    public async Task<IActionResult> Delete(string targetType, string targetId, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId) || targetType is not ("venue" or "provider") || !Guid.TryParse(targetId, out var targetGuid))
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "El favorito no existe.");
        }

        var deleted = await favorites.DeleteAsync(userId, targetType, targetGuid.ToString("D"), cancellationToken);
        return deleted ? NoContent() : Problem(statusCode: StatusCodes.Status404NotFound, title: "El favorito no existe.");
    }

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
