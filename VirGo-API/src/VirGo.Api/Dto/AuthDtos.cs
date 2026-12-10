namespace VirGo.Api.Dto;

public sealed record LoginRequest(string? Email, string? Password);

public sealed record RefreshRequest(string? RefreshToken);

/// <summary>`Role` es opcional: `client` (por omisión), `owner` o `provider`. Nunca `admin`.</summary>
public sealed record RegisterRequest(string? Name, string? Email, string? Password, string? Phone, string? Role = null);

public sealed record PublicUserResponse(string Id, string Name, string Role, bool IsVerified);

public sealed record PasswordForgotRequest(string? Email);

public sealed record PasswordResetRequest(string? Email, string? Code, string? Password);

public sealed record EmailVerifyRequest(string? Email, string? Code);

public sealed record EmailVerifyCodeRequest(string? Email);

/// <summary>Spec 113: segundo paso del inicio de sesión.</summary>
public sealed record MfaVerifyRequest(string? MfaToken, string? Code);

public sealed record MfaResendRequest(string? MfaToken);

public sealed record MfaConfirmRequest(string? Code);

public sealed record MfaDisableRequest(string? Password);
