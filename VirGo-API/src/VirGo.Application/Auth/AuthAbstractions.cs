using VirGo.Domain.Auth;

namespace VirGo.Application.Auth;

public sealed class DuplicateUserEmailException : Exception
{
    public DuplicateUserEmailException() : base("The user email already exists.")
    {
    }
}

public interface IUserRepository
{
    Task<User?> FindByEmailAsync(string email, CancellationToken cancellationToken = default);

    Task<User?> FindByIdAsync(string id, CancellationToken cancellationToken = default);

    Task AddAsync(User user, CancellationToken cancellationToken = default);

    Task UpdateAsync(User user, CancellationToken cancellationToken = default);

    Task<User?> RecordFailedLoginAsync(
        string userId,
        DateTime now,
        int lockoutThreshold,
        TimeSpan lockoutDuration,
        CancellationToken cancellationToken = default);

    Task ResetLoginFailuresAsync(string userId, DateTime now, CancellationToken cancellationToken = default);

    Task SetPasswordAsync(string userId, string passwordHash, DateTime now, CancellationToken cancellationToken = default);

    /// <summary>Liga al usuario con su perfil de proveedor (RF-04 de 037).</summary>
    Task SetProviderIdAsync(string userId, string providerId, CancellationToken cancellationToken = default);

    Task<bool> SetVerifiedAsync(string userId, DateTime now, CancellationToken cancellationToken = default);

    /// <summary>Spec 113: cambia nombre y teléfono. Devuelve el usuario actualizado, o null si no existe.</summary>
    Task<User?> UpdateProfileAsync(string userId, string name, string phone, DateTime now, CancellationToken cancellationToken = default);

    /// <summary>Spec 113: activa o desactiva la verificación en dos pasos.</summary>
    Task SetMfaEnabledAsync(string userId, bool enabled, DateTime now, CancellationToken cancellationToken = default);
}

public sealed record PasswordReset(
    string Id,
    string UserId,
    string Purpose,
    string CodeHash,
    int Attempts,
    DateTime ExpiresAt);

public interface IPasswordResetRepository
{
    Task ReplaceAsync(PasswordReset reset, CancellationToken cancellationToken = default);
    Task<PasswordReset?> FindAsync(string userId, string purpose, CancellationToken cancellationToken = default);
    Task<bool> IncrementAttemptsAsync(string id, CancellationToken cancellationToken = default);
    Task DeleteAsync(string id, CancellationToken cancellationToken = default);
}

public interface ISessionRepository
{
    Task<Session?> FindAsync(string sessionId, string userId, CancellationToken cancellationToken = default);

    Task AddAsync(Session session, CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically rotates the current refresh token. A previously used token revokes its entire session.
    /// Returns null for an unknown or expired token, or after replay has revoked the session.
    /// </summary>
    Task<Session?> RotateTokenAsync(
        string presentedTokenHash,
        string replacementTokenHash,
        DateTime now,
        DateTime expiresAt,
        DateTime purgeAt,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(string sessionId, string userId, CancellationToken cancellationToken = default);

    Task DeleteAllAsync(string userId, CancellationToken cancellationToken = default);
}

public interface IPasswordHasher
{
    string Hash(User user, string password);

    bool Verify(User user, string passwordHash, string password);
}

public interface ITokenService
{
    string CreateAccessToken(User user, Session session, DateTime utcNow);
}

public interface IRefreshTokenGenerator
{
    string Create();

    string Hash(string token);
}
