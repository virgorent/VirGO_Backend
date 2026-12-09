using VirGo.Application.Abstractions;

namespace VirGo.Application.Auth;

public enum ChangePasswordResult
{
    Changed,
    NotFound,
    WrongPassword,
    LockedOut
}

/// <summary>
/// Spec 113: cambia la contraseña con sesión iniciada. Pide la actual, cuenta los intentos fallidos igual que el
/// login (5 intentos, 15 minutos de bloqueo) y cierra todas las sesiones al cambiarla.
/// </summary>
public sealed class ChangePasswordHandler(
    IUserRepository users,
    ISessionRepository sessions,
    IPasswordHasher passwordHasher,
    IClock clock)
{
    private const int LockoutThreshold = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    public async Task<ChangePasswordResult> HandleAsync(
        string userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken);
        if (user is null) return ChangePasswordResult.NotFound;

        var now = clock.UtcNow;
        if (user.LockoutEndsAt is { } lockoutEndsAt && lockoutEndsAt > now) return ChangePasswordResult.LockedOut;

        if (!passwordHasher.Verify(user, user.PasswordHash, currentPassword))
        {
            var updated = await users.RecordFailedLoginAsync(user.Id, now, LockoutThreshold, LockoutDuration, cancellationToken);
            return updated?.LockoutEndsAt is { } endsAt && endsAt > now
                ? ChangePasswordResult.LockedOut
                : ChangePasswordResult.WrongPassword;
        }

        await users.SetPasswordAsync(user.Id, passwordHasher.Hash(user, newPassword), now, cancellationToken);
        await users.ResetLoginFailuresAsync(user.Id, now, cancellationToken);
        await sessions.DeleteAllAsync(user.Id, cancellationToken);
        return ChangePasswordResult.Changed;
    }
}
