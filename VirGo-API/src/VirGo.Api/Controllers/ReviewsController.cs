using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VirGo.Api.Dto;
using VirGo.Application.Providers;
using VirGo.Domain.Auth;
using VirGo.Domain.Providers;
using VirGo.Application.Moderation;

namespace VirGo.Api.Controllers;

[ApiController]
[Route("api/v1/reviews")]
public sealed class ReviewsController(CreateReviewHandler createReview, ReplyReviewHandler replyReview, IReviewRepository reviews) : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = "client")]
    public async Task<IActionResult> Create(CreateReviewRequest? request, CancellationToken cancellationToken)
    {
        var authorId = CurrentUserId();
        if (authorId is null) return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "La sesión no es válida o expiró.");
        var errors = ValidateCreate(request);
        if (errors.Count > 0) return ValidationProblem(errors);

        var result = await createReview.HandleAsync(
            authorId,
            Guid.Parse(request!.TargetId!).ToString("D"),
            Guid.Parse(request.BookingId!).ToString("D"),
            request.Stars!.Value,
            request.Text!.Trim(),
            cancellationToken);
        return result.Failure switch
        {
            CreateReviewFailure.None => StatusCode(StatusCodes.Status201Created, ToResponse(result.Review!, mine: true)),
            CreateReviewFailure.UserNotFound => Problem(statusCode: StatusCodes.Status401Unauthorized, title: "La sesión no es válida o expiró."),
            CreateReviewFailure.BookingNotFound => Problem(statusCode: StatusCodes.Status404NotFound, title: "La reservación no existe."),
            CreateReviewFailure.BookingNotOwned => Problem(statusCode: StatusCodes.Status403Forbidden, title: "La reservación no pertenece a esta cuenta."),
            CreateReviewFailure.BookingVenueMismatch => ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                ["bookingId"] = ["bookingId debe corresponder al salón reseñado."]
            }),
            CreateReviewFailure.BookingNotEligible => Problem(statusCode: StatusCodes.Status409Conflict, title: "La reservación aún no es elegible para reseña."),
            CreateReviewFailure.VenueNotFound => Problem(statusCode: StatusCodes.Status404NotFound, title: "El salón no existe."),
            CreateReviewFailure.Duplicate => Problem(statusCode: StatusCodes.Status409Conflict, title: "Ya existe una reseña de esta persona para el salón."),
            _ => Problem(statusCode: StatusCodes.Status500InternalServerError, title: "No se pudo guardar la reseña.")
        };
    }

    [HttpPost("{id}/reply")]
    [Authorize(Roles = "owner,provider")]
    public async Task<IActionResult> Reply(string id, ReplyReviewRequest? request, CancellationToken cancellationToken)
    {
        var actorId = CurrentUserId();
        if (actorId is null) return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "La sesión no es válida o expiró.");
        if (!Guid.TryParse(id, out var parsedId)) return Problem(statusCode: StatusCodes.Status404NotFound, title: "La reseña no existe.");
        var errors = ValidateReply(request);
        if (errors.Count > 0) return ValidationProblem(errors);

        var actorRole = User.IsInRole("owner") ? UserRole.Owner : UserRole.Provider;
        var result = await replyReview.HandleAsync(parsedId.ToString("D"), actorId, actorRole, request!.Text!.Trim(), cancellationToken);
        return result.Failure switch
        {
            ReplyReviewFailure.None => Ok(ToResponse(result.Review!)),
            ReplyReviewFailure.NotFound => Problem(statusCode: StatusCodes.Status404NotFound, title: "La reseña no existe."),
            ReplyReviewFailure.NotAuthorized => Problem(statusCode: StatusCodes.Status404NotFound, title: "La reseña no existe."),
            _ => Problem(statusCode: StatusCodes.Status500InternalServerError, title: "No se pudo guardar la respuesta.")
        };
    }

    // `076`: solo quien escribió la reseña la edita; ajena o inexistente responde 404 sin revelar nada.
    [HttpPatch("{id}")]
    [Authorize(Roles = "client")]
    public async Task<IActionResult> Update(string id, UpdateReviewRequest? request, CancellationToken cancellationToken)
    {
        var authorId = CurrentUserId();
        if (authorId is null) return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "La sesión no es válida o expiró.");
        if (!Guid.TryParse(id, out var parsedId)) return Problem(statusCode: StatusCodes.Status404NotFound, title: "La reseña no existe.");
        var errors = ValidateUpdate(request);
        if (errors.Count > 0) return ValidationProblem(errors);

        var reviewId = parsedId.ToString("D");
        var current = await reviews.FindByIdAsync(reviewId, cancellationToken);
        if (current is null || current.AuthorId != authorId) return Problem(statusCode: StatusCodes.Status404NotFound, title: "La reseña no existe.");
        var updated = await reviews.UpdateByAuthorAsync(
            reviewId,
            authorId,
            request!.Stars ?? current.Stars,
            request.Text?.Trim() ?? current.Text,
            cancellationToken);
        return updated is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "La reseña no existe.")
            : Ok(ToResponse(updated, mine: true));
    }

    // `077`: solo quien escribió la reseña la borra; el rating del salón se recalcula.
    [HttpDelete("{id}")]
    [Authorize(Roles = "client")]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        var authorId = CurrentUserId();
        if (authorId is null) return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "La sesión no es válida o expiró.");
        if (!Guid.TryParse(id, out var parsedId)) return Problem(statusCode: StatusCodes.Status404NotFound, title: "La reseña no existe.");
        return await reviews.DeleteByAuthorAsync(parsedId.ToString("D"), authorId, cancellationToken)
            ? NoContent()
            : Problem(statusCode: StatusCodes.Status404NotFound, title: "La reseña no existe.");
    }

    private static Dictionary<string, string[]> ValidateUpdate(UpdateReviewRequest? request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (request is null || (request.Stars is null && request.Text is null))
        {
            errors["body"] = ["Envía stars, text o ambos."];
            return errors;
        }

        if (request.Stars is < 1 or > 5) errors["stars"] = ["stars debe ser un entero entre 1 y 5."];
        if (request.Text is not null && (string.IsNullOrWhiteSpace(request.Text) || request.Text.Trim().Length > 1000))
        {
            errors["text"] = ["text admite de 1 a 1000 caracteres."];
        }
        TextModeration.Check(errors, "text", request.Text);
        return errors;
    }

    private static Dictionary<string, string[]> ValidateCreate(CreateReviewRequest? request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (request is null)
        {
            errors["body"] = ["El cuerpo es obligatorio."];
            return errors;
        }

        if (!string.Equals(request.TargetType, "venue", StringComparison.Ordinal)) errors["targetType"] = ["targetType debe ser venue."];
        if (!Guid.TryParse(request.TargetId, out _)) errors["targetId"] = ["targetId debe ser un UUID válido."];
        if (!Guid.TryParse(request.BookingId, out _)) errors["bookingId"] = ["bookingId debe ser un UUID válido."];
        if (request.Stars is null or < 1 or > 5) errors["stars"] = ["stars debe ser un entero entre 1 y 5."];
        if (string.IsNullOrWhiteSpace(request.Text) || request.Text.Trim().Length > 1000)
        {
            errors["text"] = ["text es obligatorio y admite hasta 1000 caracteres."];
        }
        TextModeration.Check(errors, "text", request.Text);
        return errors;
    }

    private static Dictionary<string, string[]> ValidateReply(ReplyReviewRequest? request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (request is null)
        {
            errors["body"] = ["El cuerpo es obligatorio."];
            return errors;
        }

        if (string.IsNullOrWhiteSpace(request.Text) || request.Text.Trim().Length > 1000)
        {
            errors["text"] = ["text es obligatorio y admite hasta 1000 caracteres."];
        }
        TextModeration.Check(errors, "text", request.Text);
        return errors;
    }

    private string? CurrentUserId()
    {
        var userId = User.FindFirstValue("sub");
        return string.IsNullOrWhiteSpace(userId) ? null : userId;
    }

    private static ReviewResponse ToResponse(ReviewRecord review, bool mine = false) => new(
        review.Id,
        review.AuthorName,
        review.Stars,
        review.Text,
        review.CreatedAt,
        review.Reply is null ? null : new ReviewReplyResponse(review.Reply.Text, review.Reply.At),
        mine);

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
