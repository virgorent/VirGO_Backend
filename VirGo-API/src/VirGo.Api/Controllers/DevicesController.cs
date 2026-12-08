using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VirGo.Application.Abstractions;
using VirGo.Application.Push;

namespace VirGo.Api.Controllers;

// Teléfonos para notificaciones push (spec 105). El token de FCM nunca va en la URL y no se acepta userId del cliente.
[ApiController]
[Route("api/v1/devices")]
[Authorize]
public sealed class DevicesController(IDeviceRepository devices, IClock clock) : ControllerBase
{
    public const int MaxTokenLength = 512;
    public const int MaxAppVersionLength = 20;
    public const int MaxDevicesPerUser = 10;

    [HttpPost]
    public async Task<IActionResult> Register(RegisterDeviceRequest? request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var token = request?.Token?.Trim() ?? string.Empty;
        if (token.Length is 0 or > MaxTokenLength) errors["token"] = [$"token debe tener entre 1 y {MaxTokenLength} caracteres."];
        if (request?.Platform != "android") errors["platform"] = ["platform debe ser android."];
        var appVersion = string.IsNullOrWhiteSpace(request?.AppVersion) ? null : request.AppVersion.Trim();
        if (appVersion is { Length: > MaxAppVersionLength }) errors["appVersion"] = [$"appVersion admite como máximo {MaxAppVersionLength} caracteres."];
        if (errors.Count > 0) return ValidationProblem(errors);

        var device = await devices.RegisterAsync(userId, token, "android", appVersion, clock.UtcNow, MaxDevicesPerUser, cancellationToken);
        return Ok(new { deviceId = device.Id, platform = device.Platform, appVersion = device.AppVersion, updatedAt = device.UpdatedAt });
    }

    // 204 siempre: no revela si el id existe o es de otra persona.
    [HttpDelete("{deviceId}")]
    public async Task<IActionResult> Remove(string deviceId, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        if (Guid.TryParse(deviceId, out var parsed)) await devices.DeleteAsync(userId, parsed.ToString("D"), cancellationToken);
        return NoContent();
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

public sealed record RegisterDeviceRequest(string? Token, string? Platform, string? AppVersion);
