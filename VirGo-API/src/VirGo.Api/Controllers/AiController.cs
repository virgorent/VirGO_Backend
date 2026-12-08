using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VirGo.Application.Ai;

namespace VirGo.Api.Controllers;

// IA para el cliente (spec 906): ideas de decoración y asistente de planeación con Gemini.
// Apagado por configuración responde 503; el límite diario por persona, 429.
[ApiController]
[Route("api/v1")]
[Authorize(Roles = "client")]
public sealed class AiController(AiIdeasHandler ideas, AssistantHandler assistant) : ControllerBase
{
    [HttpPost("ai/ideas")]
    public async Task<IActionResult> Ideas(IdeasRequest? request, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        if (request is null) return ValidationProblem(new Dictionary<string, string[]> { ["body"] = ["El cuerpo es obligatorio."] });

        var outcome = await ideas.HandleAsync(new IdeasCommand(userId, request.EventType, request.Guests, request.Budget), cancellationToken);
        return outcome.Kind == AiOutcomeKind.Ok
            ? Ok(new { data = outcome.Value!.Select(idea => new { title = idea.Title, description = idea.Description, cost = idea.Cost }) })
            : ToProblem(outcome.Kind, outcome.Errors);
    }

    [HttpPost("assistant/messages")]
    public async Task<IActionResult> Message(AssistantMessageRequest? request, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        if (request is null) return ValidationProblem(new Dictionary<string, string[]> { ["body"] = ["El cuerpo es obligatorio."] });

        var history = request.History?.Select(turn => new AiTurn(turn.Role ?? string.Empty, turn.Text ?? string.Empty)).ToArray();
        var outcome = await assistant.HandleAsync(new AssistantCommand(userId, request.Message, request.EventId, history), cancellationToken);
        if (outcome.Kind != AiOutcomeKind.Ok) return ToProblem(outcome.Kind, outcome.Errors);

        var reply = outcome.Value!;
        return StatusCode(StatusCodes.Status201Created, new { id = reply.Id, reply = reply.Reply, uncertain = reply.Uncertain, createdAt = reply.CreatedAt });
    }

    private IActionResult ToProblem(AiOutcomeKind kind, IDictionary<string, string[]>? errors) => kind switch
    {
        AiOutcomeKind.Invalid => ValidationProblem(new Dictionary<string, string[]>(errors ?? new Dictionary<string, string[]>(), StringComparer.Ordinal)),
        AiOutcomeKind.NotFound => NotFound(),
        AiOutcomeKind.UserLimitReached => Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Llegaste al límite diario del asistente. Intenta mañana."),
        AiOutcomeKind.Disabled => Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "El asistente no está disponible por ahora."),
        _ => Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "El asistente no pudo responder. Intenta de nuevo más tarde.")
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

public sealed record IdeasRequest(string? EventType, int? Guests, decimal? Budget);

public sealed record AssistantTurnRequest(string? Role, string? Text);

public sealed record AssistantMessageRequest(string? Message, string? EventId, IReadOnlyList<AssistantTurnRequest>? History);
