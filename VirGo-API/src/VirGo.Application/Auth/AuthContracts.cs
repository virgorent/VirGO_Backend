using VirGo.Application.Abstractions;
using VirGo.Domain.Auth;

namespace VirGo.Application.Auth;

public sealed record LoginCommand(string Email, string Password);

public sealed record LoginResult(
    string AccessToken,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    User User);

public enum LoginFailure
{
    InvalidRequest,
    InvalidCredentials,
    LockedOut
}

public sealed record LoginOutcome(LoginResult? Result, LoginFailure? Failure, int? RetryAfterSeconds = null, MfaLoginChallenge? Mfa = null)
{
    public bool IsSuccess => Result is not null;
}

public sealed class RefreshHandler(
    IUserRepository users,
    ISessionRepository sessions,
    ITokenService tokens,
    IRefreshTokenGenerator refreshTokens,
    IClock clock)
{
    private const int RefreshTokenDays = 30;
    private const int PurgeGraceDays = 7;
    public const int MaxRefreshTokenLength = 128;

    public async Task<LoginResult?> HandleAsync(string? presentedToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(presentedToken) || presentedToken.Length > MaxRefreshTokenLength) return null;

        var now = clock.UtcNow;
        var replacementToken = refreshTokens.Create();
        var session = await sessions.RotateTokenAsync(
            refreshTokens.Hash(presentedToken),
            refreshTokens.Hash(replacementToken),
            now,
            now.AddDays(RefreshTokenDays),
            now.AddDays(RefreshTokenDays + PurgeGraceDays),
            cancellationToken);
        if (session is null) return null;

        var user = await users.FindByIdAsync(session.UserId, cancellationToken);
        if (user is null)
        {
            await sessions.DeleteAsync(session.Id, session.UserId, cancellationToken);
            return null;
        }

        return new LoginResult(tokens.CreateAccessToken(user, session, now), replacementToken, session.ExpiresAt, user);
    }
}

public sealed record RegisterCommand(string Name, string Email, string Password, string Phone, UserRole Role = UserRole.Client);

public enum RegisterFailure
{
    InvalidRequest,
    EmailAlreadyExists
}

public sealed record RegisterOutcome(User? User, RegisterFailure? Failure)
{
    public bool IsSuccess => User is not null;
}
