using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Application.Safety;

namespace VirGo.Api.Controllers;

// Spec 113: denunciar contenido o personas. Cualquier rol con sesión; la denuncia queda guardada para revisión.
[ApiController]
[Route("api/v1/reports")]
[Authorize]
public sealed class ReportsController(IReportRepository reports, IUserRepository users, IClock clock) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(CreateReportRequest? request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var targetType = request?.TargetType;
        if (targetType is null || !SafetyCatalog.TargetTypes.Contains(targetType, StringComparer.Ordinal))
        {
            errors["targetType"] = ["targetType debe ser user, message, review, venue o provider."];
        }
        if (!Guid.TryParse(request?.TargetId, out var targetGuid)) errors["targetId"] = ["targetId debe ser un UUID válido."];
        if (request?.Reason is null || !SafetyCatalog.Reasons.Contains(request.Reason, StringComparer.Ordinal))
        {
            errors["reason"] = ["reason debe ser spam, inappropriate, harassment, fraud u other."];
        }
        var details = string.IsNullOrWhiteSpace(request?.Details) ? null : request.Details.Trim();
        if (details is { Length: > SafetyCatalog.MaxDetailsLength })
        {
            errors["details"] = [$"details admite como máximo {SafetyCatalog.MaxDetailsLength} caracteres."];
        }
        if (errors.Count > 0) return SafetyProblems.Validation(this, errors);

        var targetId = targetGuid.ToString("D");
        if (targetType == "user")
        {
            if (targetId == userId) return SafetyProblems.Validation(this, new() { ["targetId"] = ["No puedes denunciarte a ti mismo."] });
            if (await users.FindByIdAsync(targetId, cancellationToken) is null) return NotFound();
        }

        var report = await reports.AddIfAbsentAsync(
            new Report(Guid.NewGuid().ToString("D"), userId, targetType!, targetId, request!.Reason!, details, "open", clock.UtcNow),
            cancellationToken);
        return Created($"/api/v1/reports/{report.Id}", new { id = report.Id });
    }
}

// Spec 113: bloquear a otra persona. Un bloqueo en cualquier sentido impide iniciar chats y mandar mensajes entre los dos.
[ApiController]
[Route("api/v1/blocks")]
[Authorize]
public sealed class BlocksController(IBlockRepository blocks, IUserRepository users, IClock clock) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var data = new List<object>();
        foreach (var block in await blocks.ListAsync(userId, cancellationToken))
        {
            var blocked = await users.FindByIdAsync(block.BlockedUserId, cancellationToken);
            data.Add(new { userId = block.BlockedUserId, name = blocked?.Name ?? "Cuenta eliminada", blockedAt = block.CreatedAt });
        }
        return Ok(new { data });
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateBlockRequest? request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        if (!Guid.TryParse(request?.UserId, out var parsed))
        {
            return SafetyProblems.Validation(this, new() { ["userId"] = ["userId debe ser un UUID válido."] });
        }

        var blockedUserId = parsed.ToString("D");
        if (blockedUserId == userId) return SafetyProblems.Validation(this, new() { ["userId"] = ["No puedes bloquearte a ti mismo."] });
        if (await users.FindByIdAsync(blockedUserId, cancellationToken) is null) return NotFound();

        await blocks.AddAsync(new Block(Guid.NewGuid().ToString("D"), userId, blockedUserId, clock.UtcNow), cancellationToken);
        return NoContent();
    }

    // 204 siempre: desbloquear a alguien que no estaba bloqueado no es un error.
    [HttpDelete("{blockedUserId}")]
    public async Task<IActionResult> Remove(string blockedUserId, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        if (Guid.TryParse(blockedUserId, out var parsed)) await blocks.RemoveAsync(userId, parsed.ToString("D"), cancellationToken);
        return NoContent();
    }
}

internal static class SafetyProblems
{
    public static ObjectResult Validation(ControllerBase controller, Dictionary<string, string[]> errors)
    {
        var problem = new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "La solicitud tiene datos inválidos.",
            Instance = controller.Request.Path
        };
        problem.Extensions["traceId"] = controller.HttpContext.TraceIdentifier;
        return new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status400BadRequest,
            ContentTypes = ["application/problem+json"]
        };
    }
}

public sealed record CreateReportRequest(string? TargetType, string? TargetId, string? Reason, string? Details);

public sealed record CreateBlockRequest(string? UserId);
