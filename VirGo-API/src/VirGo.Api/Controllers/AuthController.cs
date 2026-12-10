using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VirGo.Application.Auth;
using VirGo.Application.Moderation;
using VirGo.Application.Email;
using VirGo.Api.Dto;
using VirGo.Domain.Auth;

namespace VirGo.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(
    LoginHandler loginHandler,
    RefreshHandler refreshHandler,
    RegisterHandler registerHandler,
    LogoutHandler logoutHandler,
    PasswordRecoveryHandler recoveryHandler,
    ChangePasswordHandler changePasswordHandler,
    MfaHandler mfaHandler) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 100)
        {
            errors["name"] = ["El nombre es obligatorio y no puede superar 100 caracteres."];
        }
        TextModeration.Check(errors, "name", request.Name);
        if (string.IsNullOrWhiteSpace(request.Email)
            || request.Email.Trim().Length > 150
            || !new EmailAddressAttribute().IsValid(request.Email.Trim()))
        {
            errors["email"] = ["El correo debe tener un formato válido y no puede superar 150 caracteres."];
        }
        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8 || request.Password.Length > 128)
        {
            errors["password"] = ["La contraseña debe tener entre 8 y 128 caracteres."];
        }
        if (string.IsNullOrWhiteSpace(request.Phone) || request.Phone.Trim().Length > 16)
        {
            errors["phone"] = ["El teléfono es obligatorio y no puede superar 16 caracteres."];
        }
        if (!TryParsePublicRole(request.Role, out var role))
        {
            errors["role"] = ["El rol debe ser client, owner o provider."];
        }
        if (errors.Count > 0)
        {
            return ValidationProblem(errors);
        }

        RegisterOutcome outcome;
        try
        {
            outcome = await registerHandler.HandleAsync(
                new RegisterCommand(request.Name!, request.Email!, request.Password!, request.Phone!, role),
                cancellationToken);
        }
        catch (DuplicateUserEmailException)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "El correo ya está registrado.");
        }
        if (outcome.Failure == RegisterFailure.EmailAlreadyExists)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "El correo ya está registrado.");
        }

        var user = outcome.User!;
        await recoveryHandler.RequestAsync(user.Email, EmailTemplates.EmailVerification, cancellationToken);
        return Created($"/api/v1/users/{user.Id}", new
        {
            id = user.Id,
            name = user.Name,
            email = user.Email,
            phone = user.Phone,
            role = user.Role.ToString().ToLowerInvariant(),
            isVerified = user.IsVerified
        });
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var validationErrors = Validate(request);
        if (validationErrors.Count > 0)
        {
            return ValidationProblem(validationErrors);
        }

        var outcome = await loginHandler.HandleAsync(
            new LoginCommand(request.Email!.Trim(), request.Password!),
            cancellationToken);
        if (outcome.Failure == LoginFailure.LockedOut)
        {
            Response.Headers.RetryAfter = (outcome.RetryAfterSeconds ?? 900).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Demasiados intentos. Intenta de nuevo más tarde.");
        }

        if (outcome.Mfa is { } challenge)
        {
            return Ok(new
            {
                mfaRequired = true,
                mfaToken = challenge.MfaToken,
                expiresInSeconds = challenge.ExpiresInSeconds
            });
        }

        if (!outcome.IsSuccess)
        {
            return InvalidCredentials();
        }

        return Ok(LoginResponse(outcome.Result!));
    }

    /// <summary>Spec 113: segundo paso del inicio de sesión con el código enviado por correo.</summary>
    [HttpPost("mfa/verify")]
    [AllowAnonymous]
    public async Task<IActionResult> VerifyMfa(MfaVerifyRequest request, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(request.MfaToken) || request.MfaToken.Length > MfaHandler.MaxTokenLength)
        {
            errors["mfaToken"] = ["mfaToken es obligatorio."];
        }
        if (!MfaHandler.IsWellFormedCode(request.Code)) errors["code"] = ["El código debe tener 6 dígitos."];
        if (errors.Count > 0) return ValidationProblem(errors);

        var outcome = await mfaHandler.VerifyAsync(request.MfaToken!, request.Code!, cancellationToken);
        return outcome.Failure switch
        {
            null => Ok(LoginResponse(outcome.Result!)),
            MfaVerifyFailure.InvalidCode => ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                ["code"] = ["El código no es válido."]
            }),
            MfaVerifyFailure.TooManyAttempts => TooManyMfaAttempts(),
            _ => InvalidMfaToken()
        };
    }

    /// <summary>Spec 113: manda un código nuevo. Un reenvío por minuto y máximo 3 por inicio de sesión.</summary>
    [HttpPost("mfa/resend")]
    [AllowAnonymous]
    public async Task<IActionResult> ResendMfa(MfaResendRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.MfaToken) || request.MfaToken.Length > MfaHandler.MaxTokenLength)
        {
            return ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal) { ["mfaToken"] = ["mfaToken es obligatorio."] });
        }

        return await mfaHandler.ResendAsync(request.MfaToken, cancellationToken) switch
        {
            MfaResendResult.Sent => Accepted(),
            MfaResendResult.Throttled => MfaResendThrottled(),
            _ => InvalidMfaToken()
        };
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<IActionResult> Refresh(RefreshRequest? request, CancellationToken cancellationToken)
    {
        var token = request?.RefreshToken;
        if (string.IsNullOrWhiteSpace(token) || token.Length > RefreshHandler.MaxRefreshTokenLength)
        {
            return ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                ["refreshToken"] = [$"refreshToken es obligatorio y no puede superar {RefreshHandler.MaxRefreshTokenLength} caracteres."]
            });
        }

        var result = await refreshHandler.HandleAsync(token, cancellationToken);
        return result is null ? InvalidRefreshToken() : Ok(TokenResponse(result));
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var userId = User.FindFirst("sub")?.Value;
        var sessionId = User.FindFirst("sid")?.Value;
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(sessionId))
        {
            return InvalidCredentials();
        }

        var deleted = await logoutHandler.HandleAsync(userId, sessionId, cancellationToken);
        return deleted ? NoContent() : InvalidCredentials();
    }

    [HttpPost("password/forgot")]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword(PasswordForgotRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || request.Email.Trim().Length > 150 || !new EmailAddressAttribute().IsValid(request.Email.Trim()))
        {
            return ValidationProblem(new Dictionary<string, string[]> { ["email"] = ["El correo debe tener un formato válido."] });
        }

        await recoveryHandler.RequestAsync(request.Email, EmailTemplates.PasswordReset, cancellationToken);
        return Accepted(new { message = "Si el correo existe, recibirás instrucciones para continuar." });
    }

    [HttpPost("password/reset")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword(PasswordResetRequest request, CancellationToken cancellationToken)
    {
        if (!ValidCodeRequest(request.Email, request.Code, request.Password, out var errors)) return ValidationProblem(errors);
        var reset = await recoveryHandler.ResetPasswordAsync(request.Email!, request.Code!, request.Password!, cancellationToken);
        return reset ? NoContent() : Problem(statusCode: StatusCodes.Status400BadRequest, title: "El código no es válido o ya expiró.");
    }

    /// <summary>Spec 113: cambia la contraseña con sesión iniciada. Al cambiarla se cierran todas las sesiones.</summary>
    [HttpPost("password/change")]
    [Authorize]
    public async Task<IActionResult> ChangePassword(PasswordChangeRequest request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(request.CurrentPassword)) errors["currentPassword"] = ["Escribe tu contraseña actual."];
        if (string.IsNullOrEmpty(request.NewPassword) || request.NewPassword.Length < 8 || request.NewPassword.Length > 128)
        {
            errors["newPassword"] = ["La contraseña debe tener entre 8 y 128 caracteres."];
        }
        else if (request.NewPassword == request.CurrentPassword)
        {
            errors["newPassword"] = ["La nueva contraseña debe ser distinta de la actual."];
        }
        if (errors.Count > 0) return ValidationProblem(errors);

        var result = await changePasswordHandler.HandleAsync(userId, request.CurrentPassword!, request.NewPassword!, cancellationToken);
        return result switch
        {
            ChangePasswordResult.Changed => NoContent(),
            ChangePasswordResult.WrongPassword => ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal) { ["currentPassword"] = ["La contraseña actual no es correcta."] }),
            ChangePasswordResult.LockedOut => Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Demasiados intentos. Intenta de nuevo más tarde."),
            _ => Unauthorized()
        };
    }

    [HttpPost("email/verify")]
    [AllowAnonymous]
    public async Task<IActionResult> VerifyEmail(EmailVerifyRequest request, CancellationToken cancellationToken)
    {
        if (!ValidCodeRequest(request.Email, request.Code, null, out var errors)) return ValidationProblem(errors);
        var verified = await recoveryHandler.VerifyEmailAsync(request.Email!, request.Code!, cancellationToken);
        return verified ? NoContent() : Problem(statusCode: StatusCodes.Status400BadRequest, title: "El código no es válido o ya expiró.");
    }

    /// <summary>Spec 112: reenvía el código de verificación. Siempre 204, exista o no la cuenta.</summary>
    [HttpPost("email/verify/request")]
    [AllowAnonymous]
    public async Task<IActionResult> RequestEmailVerification(EmailVerifyCodeRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || request.Email.Trim().Length > 150 || !new EmailAddressAttribute().IsValid(request.Email.Trim()))
        {
            return ValidationProblem(new Dictionary<string, string[]> { ["email"] = ["El correo debe tener un formato válido."] });
        }

        await recoveryHandler.ResendVerificationAsync(request.Email, cancellationToken);
        return NoContent();
    }

    private static bool ValidCodeRequest(string? email, string? code, string? password, out Dictionary<string, string[]> errors)
    {
        errors = new(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(email) || !new EmailAddressAttribute().IsValid(email.Trim())) errors["email"] = ["El correo debe tener un formato válido."];
        if (string.IsNullOrWhiteSpace(code) || code.Length != 6 || !code.All(char.IsDigit)) errors["code"] = ["El código debe tener 6 dígitos."];
        if (password is not null && (password.Length < 8 || password.Length > 128)) errors["password"] = ["La contraseña debe tener entre 8 y 128 caracteres."];
        return errors.Count == 0;
    }

    private static Dictionary<string, string[]> Validate(LoginRequest request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(request.Email) || !new EmailAddressAttribute().IsValid(request.Email.Trim()))
        {
            errors["email"] = ["El correo debe tener un formato válido."];
        }

        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length > 128)
        {
            errors["password"] = ["La contraseña es obligatoria y no puede superar 128 caracteres."];
        }

        return errors;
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

    private ObjectResult InvalidCredentials()
    {
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = "Correo o contraseña incorrectos.",
            Instance = Request.Path
        };
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status401Unauthorized,
            ContentTypes = ["application/problem+json"]
        };
    }

    private ObjectResult InvalidRefreshToken()
    {
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = "El token de renovación no es válido o ya expiró.",
            Instance = Request.Path
        };
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status401Unauthorized,
            ContentTypes = ["application/problem+json"]
        };
    }

    private ObjectResult InvalidMfaToken()
    {
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = "La verificación expiró. Inicia sesión de nuevo.",
            Instance = Request.Path
        };
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status401Unauthorized,
            ContentTypes = ["application/problem+json"]
        };
    }

    private ObjectResult TooManyMfaAttempts() =>
        Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Demasiados intentos. Inicia sesión de nuevo.");

    private ObjectResult MfaResendThrottled()
    {
        Response.Headers.RetryAfter = ((int)MfaHandler.ResendCooldown.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
        return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Espera un momento antes de pedir otro código.");
    }

    /// <summary>Respuesta de inicio de sesión completo (login sin MFA y mfa/verify). Spec 003 y 113.</summary>
    private static object LoginResponse(LoginResult result) => new
    {
        mfaRequired = false,
        accessToken = result.AccessToken,
        tokenType = "Bearer",
        expiresIn = 900,
        refreshToken = result.RefreshToken,
        refreshTokenExpiresAt = result.RefreshTokenExpiresAt,
        user = new
        {
            id = result.User.Id,
            name = result.User.Name,
            email = result.User.Email,
            role = result.User.Role.ToString().ToLowerInvariant()
        }
    };

    private static object TokenResponse(LoginResult result) => new
    {
        accessToken = result.AccessToken,
        tokenType = "Bearer",
        expiresIn = 900,
        refreshToken = result.RefreshToken,
        refreshTokenExpiresAt = result.RefreshTokenExpiresAt,
        user = new
        {
            id = result.User.Id,
            name = result.User.Name,
            email = result.User.Email,
            role = result.User.Role.ToString().ToLowerInvariant()
        }
    };

    /// <summary>Roles que una persona puede elegir al registrarse; sin rol es `client`.</summary>
    private static bool TryParsePublicRole(string? value, out UserRole role)
    {
        UserRole? parsed = value switch
        {
            null or "" or "client" => UserRole.Client,
            "owner" => UserRole.Owner,
            "provider" => UserRole.Provider,
            _ => null
        };
        role = parsed ?? UserRole.Client;
        return parsed is not null;
    }
}

public sealed record PasswordChangeRequest(string? CurrentPassword, string? NewPassword);
