using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VirGo.Application.Media;

namespace VirGo.Api.Controllers;

// Subida de fotos (spec 904): URL prefirmada de S3 y confirmación con revisión de bytes reales y moderación (spec 907).
[ApiController]
[Route("api/v1/uploads")]
[Authorize(Roles = "owner,provider")]
public sealed class UploadsController(UploadHandler uploads) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(CreateUploadRequest? request, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        if (request is null) return ValidationProblem(new Dictionary<string, string[]> { ["body"] = ["El cuerpo es obligatorio."] });

        var outcome = await uploads.CreateAsync(userId, request.Purpose, request.ContentType, request.Size, cancellationToken);
        if (outcome.Kind != UploadOutcomeKind.Ok) return ToProblem(outcome.Kind, outcome.Errors);

        var ticket = outcome.Value!;
        return StatusCode(StatusCodes.Status201Created, new
        {
            uploadUrl = ticket.UploadUrl,
            url = ticket.Url,
            key = ticket.Key,
            expiresAt = ticket.ExpiresAt,
            method = "PUT",
            headers = new Dictionary<string, string> { ["Content-Type"] = ticket.ContentType }
        });
    }

    [HttpPost("confirm")]
    public async Task<IActionResult> Confirm(ConfirmUploadRequest? request, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();

        var outcome = await uploads.ConfirmAsync(userId, request?.Key, cancellationToken);
        return outcome.Kind == UploadOutcomeKind.Ok ? Ok(new { url = outcome.Value }) : ToProblem(outcome.Kind, outcome.Errors);
    }

    private ObjectResult ToProblem(UploadOutcomeKind kind, Dictionary<string, string[]>? errors) => kind switch
    {
        UploadOutcomeKind.Invalid => ValidationProblem(errors ?? new Dictionary<string, string[]>()),
        UploadOutcomeKind.NotFound => Problem(statusCode: StatusCodes.Status404NotFound, title: "No se encontró el archivo. Súbelo antes de confirmar."),
        UploadOutcomeKind.ModerationUnavailable => Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "No pudimos revisar la foto. Intenta de nuevo."),
        _ => Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "La subida de fotos no está disponible por ahora.")
    };

    private string? CurrentUserId()
    {
        var userId = User.FindFirstValue("sub");
        return string.IsNullOrWhiteSpace(userId) ? null : userId;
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

public sealed record CreateUploadRequest(string? Purpose, string? ContentType, long? Size);

public sealed record ConfirmUploadRequest(string? Key);
