using VirGo.Application.Abstractions;
using VirGo.Domain.Auth;

namespace VirGo.Application.Auth;

/// <summary>
/// Renueva la sesión con el refresh token (spec 013). Rota el token en cada uso: la sesión anterior se borra y
/// se crea otra, así un token ya usado no vuelve a servir. Cualquier falla responde lo mismo (sin pistas).
/// </summary>
public sealed class RefreshSessionHandler(
    IUserRepository users,
    ISessionRepository sessions,
    ITokenService tokenService,
    IRefreshTokenGenerator refreshTokenGenerator,
    IClock clock)
{
    private const int RefreshTokenDays = 30;

    public async Task<LoginResult?> HandleAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var current = await sessions.FindByTokenHashAsync(refreshTokenGenerator.Hash(refreshToken), cancellationToken);
        if (current is null || current.IsExpired(now)) return null;

        // Se borra primero: si dos peticiones usan el mismo token a la vez, solo una lo consigue.
        if (!await sessions.DeleteAsync(current.Id, current.UserId, cancellationToken)) return null;

        var user = await users.FindByIdAsync(current.UserId, cancellationToken);
        if (user is null) return null;

        var nextToken = refreshTokenGenerator.Create();
        var session = new Session
        {
            Id = Guid.NewGuid().ToString("D"),
            UserId = user.Id,
            TokenHash = refreshTokenGenerator.Hash(nextToken),
            CreatedAt = now,
            ExpiresAt = now.AddDays(RefreshTokenDays),
            PurgeAt = now.AddDays(RefreshTokenDays + 7)
        };
        await sessions.AddAsync(session, cancellationToken);

        return new LoginResult(tokenService.CreateAccessToken(user, session, now), nextToken, session.ExpiresAt, user);
    }
}
