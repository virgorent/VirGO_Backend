using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Application.Moderation;
using VirGo.Api.Dto;

namespace VirGo.Api.Controllers;

[ApiController]
[Route("api/v1/users")]
public sealed class UsersController(
    IUserRepository users,
    DeleteAccountHandler deleteAccountHandler,
    IClock clock,
    MfaHandler mfaHandler) : ControllerBase
{
    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var user = await users.FindByIdAsync(userId, cancellationToken);
        return user is null ? NotFound() : Ok(MeView(user));
    }

    /// <summary>Spec 113: edita nombre y teléfono. Los campos que no se mandan se conservan.</summary>
    [HttpPatch("me")]
    [Authorize]
    public async Task<IActionResult> UpdateMe(UpdateMeRequest? request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var current = await users.FindByIdAsync(userId, cancellationToken);
        if (current is null)
        {
            return NotFound();
        }

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var name = request?.Name is null ? current.Name : request.Name.Trim();
        var phone = request?.Phone is null ? current.Phone : request.Phone.Trim();
        if (name.Length is 0 or > 100)
        {
            errors["name"] = ["El nombre es obligatorio y no puede superar 100 caracteres."];
        }
        else if (request?.Name is not null)
        {
            TextModeration.Check(errors, "name", name);
        }
        if (phone.Length is 0 or > 16)
        {
            errors["phone"] = ["El teléfono es obligatorio y no puede superar 16 caracteres."];
        }
        if (errors.Count > 0)
        {
            var problem = new ValidationProblemDetails(errors)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "La solicitud tiene datos inválidos.",
                Instance = Request.Path
            };
            problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
            return new ObjectResult(problem) { StatusCode = StatusCodes.Status400BadRequest, ContentTypes = ["application/problem+json"] };
        }

        var updated = await users.UpdateProfileAsync(userId, name, phone, clock.UtcNow, cancellationToken);
        return updated is null ? NotFound() : Ok(MeView(updated));
    }

    private static object MeView(VirGo.Domain.Auth.User user) => new
    {
        id = user.Id,
        name = user.Name,
        email = user.Email,
        phone = user.Phone,
        role = user.Role.ToString().ToLowerInvariant(),
        isVerified = user.IsVerified,
        mfaEnabled = user.MfaEnabled
    };

    /// <summary>Spec 113: manda el código para activar la verificación en dos pasos.</summary>
    [HttpPost("me/mfa/enable")]
    [Authorize]
    public async Task<IActionResult> EnableMfa(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        return await mfaHandler.StartEnableAsync(userId, cancellationToken) switch
        {
            MfaEnableResult.Sent => Accepted(),
            MfaEnableResult.Throttled => ResendThrottled(),
            _ => NotFound()
        };
    }

    /// <summary>Spec 113: confirma el código y activa la verificación en dos pasos.</summary>
    [HttpPost("me/mfa/confirm")]
    [Authorize]
    public async Task<IActionResult> ConfirmMfa(MfaConfirmRequest request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        if (!MfaHandler.IsWellFormedCode(request.Code)) return CodeProblem("El código debe tener 6 dígitos.");

        return await mfaHandler.ConfirmEnableAsync(userId, request.Code!, cancellationToken) switch
        {
            MfaConfirmResult.Enabled => NoContent(),
            MfaConfirmResult.TooManyAttempts => Problem(
                statusCode: StatusCodes.Status429TooManyRequests,
                title: "Demasiados intentos. Pide un código nuevo."),
            _ => CodeProblem("El código no es válido.")
        };
    }

    /// <summary>Spec 113: desactiva la verificación en dos pasos. Pide la contraseña.</summary>
    [HttpPost("me/mfa/disable")]
    [Authorize]
    public async Task<IActionResult> DisableMfa(MfaDisableRequest request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        if (string.IsNullOrEmpty(request.Password) || request.Password.Length > 128)
        {
            return PasswordProblem("La contraseña es obligatoria.");
        }

        return await mfaHandler.DisableAsync(userId, request.Password, cancellationToken) switch
        {
            MfaDisableResult.Disabled => NoContent(),
            MfaDisableResult.InvalidPassword => PasswordProblem("La contraseña no es correcta."),
            _ => NotFound()
        };
    }

    private ObjectResult ResendThrottled()
    {
        Response.Headers.RetryAfter = ((int)MfaHandler.ResendCooldown.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
        return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Espera un momento antes de pedir otro código.");
    }

    private ActionResult CodeProblem(string message) =>
        ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>(StringComparer.Ordinal) { ["code"] = [message] })
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "La solicitud tiene datos inválidos."
        });

    private ActionResult PasswordProblem(string message) =>
        ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>(StringComparer.Ordinal) { ["password"] = [message] })
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "La solicitud tiene datos inválidos."
        });

    [HttpDelete("me")]
    [Authorize]
    public async Task<IActionResult> DeleteMe(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var result = await deleteAccountHandler.HandleAsync(userId, cancellationToken);
        return result == DeleteAccountResult.ActiveBookings
            ? Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Tienes reservas activas. Cancélalas o espera a que pasen antes de eliminar tu cuenta.")
            : NoContent();
    }

    [HttpGet("{id}/public")]
    [AllowAnonymous]
    public async Task<IActionResult> Public(string id, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(id, out var parsedId))
        {
            return NotFound();
        }

        var user = await users.FindByIdAsync(parsedId.ToString(), cancellationToken);
        return user is null
            ? NotFound()
            : Ok(new PublicUserResponse(
                user.Id,
                user.Name,
                user.Role.ToString().ToLowerInvariant(),
                user.IsVerified));
    }
}

public sealed record UpdateMeRequest(string? Name, string? Phone);
