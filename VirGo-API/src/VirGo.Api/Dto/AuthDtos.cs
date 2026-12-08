namespace VirGo.Api.Dto;

public sealed record LoginRequest(string? Email, string? Password);

/// <summary>`Role` es opcional: `client` (por omisión), `owner` o `provider`. Nunca `admin`.</summary>
public sealed record RegisterRequest(string? Name, string? Email, string? Password, string? Phone, string? Role = null);

public sealed record PublicUserResponse(string Id, string Name, string Role, bool IsVerified);

public sealed record PasswordForgotRequest(string? Email);

public sealed record PasswordResetRequest(string? Email, string? Code, string? Password);

public sealed record EmailVerifyRequest(string? Email, string? Code);

public sealed record EmailVerifyCodeRequest(string? Email);

/// <summary>Cuerpo de <c>POST /api/v1/auth/refresh</c> (spec 013).</summary>
public sealed record RefreshRequest(string? RefreshToken);
