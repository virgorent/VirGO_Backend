using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VirGo.Application.Contact;

namespace VirGo.Api.Controllers;

// Formulario de Ayuda (spec 096): con o sin sesión. Con sesión se liga al usuario.
[ApiController]
[Route("api/v1/contact")]
[AllowAnonymous]
public sealed class ContactController(ContactHandler handler) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Send(ContactRequest? request, CancellationToken cancellationToken)
    {
        if (request is null) return ValidationProblem(new Dictionary<string, string[]> { ["body"] = ["El cuerpo es obligatorio."] });

        var userId = User.FindFirstValue("sub");
        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocida";
        var outcome = await handler.HandleAsync(string.IsNullOrWhiteSpace(userId) ? null : userId, clientIp, request.Name, request.Email, request.Message, cancellationToken);
        return outcome.Kind switch
        {
            ContactOutcomeKind.Created => StatusCode(StatusCodes.Status201Created, new { id = outcome.Message!.Id, createdAt = outcome.Message.CreatedAt }),
            ContactOutcomeKind.RateLimited => Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Ya recibimos varios mensajes tuyos. Intenta de nuevo en una hora."),
            _ => ValidationProblem(new Dictionary<string, string[]>(outcome.Errors!, StringComparer.Ordinal))
        };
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

public sealed record ContactRequest(string? Name, string? Email, string? Message);
