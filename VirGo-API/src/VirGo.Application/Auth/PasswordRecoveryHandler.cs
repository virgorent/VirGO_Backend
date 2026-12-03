using System.Security.Cryptography;
using System.Text;
using VirGo.Application.Abstractions;
using VirGo.Application.Email;
using VirGo.Application.Jobs;

namespace VirGo.Application.Auth;

public sealed class PasswordRecoveryHandler(
    IUserRepository users,
    IPasswordResetRepository resets,
    ISessionRepository sessions,
    IPasswordHasher passwordHasher,
    IJobPublisher jobs,
    IClock clock)
{
    public async Task RequestAsync(string email, string purpose, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByEmailAsync(email.Trim().ToLowerInvariant(), cancellationToken);
        if (user is null || purpose is not (EmailTemplates.PasswordReset or EmailTemplates.EmailVerification)) return;

        var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var reset = new PasswordReset(
            Guid.NewGuid().ToString("D"),
            user.Id,
            purpose,
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code))),
            0,
            clock.UtcNow.AddMinutes(15));
        await resets.ReplaceAsync(reset, cancellationToken);
        await jobs.PublishAsync(new JobMessage(
            JobTypes.EmailSend,
            new Dictionary<string, string>
            {
                ["template"] = purpose,
                ["to"] = user.Email,
                ["code"] = code,
                ["expiresInMinutes"] = "15"
            }), cancellationToken);
    }

    /// <summary>
    /// Spec 112: manda un código nuevo de verificación. No hace nada si el correo no existe o ya está
    /// verificado (no revela cuentas) ni si ya se mandó uno hace menos de un minuto (evita reenvíos en ráfaga).
    /// </summary>
    public async Task ResendVerificationAsync(string email, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByEmailAsync(email.Trim().ToLowerInvariant(), cancellationToken);
        if (user is null || user.IsVerified) return;
        var current = await resets.FindAsync(user.Id, EmailTemplates.EmailVerification, cancellationToken);
        if (current is not null && current.ExpiresAt - CodeLifetime + ResendCooldown > clock.UtcNow) return;
        await RequestAsync(user.Email, EmailTemplates.EmailVerification, cancellationToken);
    }

    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromMinutes(1);

    public async Task<bool> ResetPasswordAsync(string email, string code, string password, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByEmailAsync(email.Trim().ToLowerInvariant(), cancellationToken);
        if (user is null) return false;
        var reset = await resets.FindAsync(user.Id, EmailTemplates.PasswordReset, cancellationToken);
        if (reset is null || reset.ExpiresAt <= clock.UtcNow || reset.Attempts >= 5) return false;
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
        if (!CryptographicOperations.FixedTimeEquals(Convert.FromHexString(reset.CodeHash), Convert.FromHexString(hash)))
        {
            await resets.IncrementAttemptsAsync(reset.Id, cancellationToken);
            return false;
        }

        await users.SetPasswordAsync(user.Id, passwordHasher.Hash(user, password), clock.UtcNow, cancellationToken);
        await sessions.DeleteAllAsync(user.Id, cancellationToken);
        await resets.DeleteAsync(reset.Id, cancellationToken);
        return true;
    }

    public async Task<bool> VerifyEmailAsync(string email, string code, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByEmailAsync(email.Trim().ToLowerInvariant(), cancellationToken);
        if (user is null) return false;
        var reset = await resets.FindAsync(user.Id, EmailTemplates.EmailVerification, cancellationToken);
        if (reset is null || reset.ExpiresAt <= clock.UtcNow || reset.Attempts >= 5) return false;
        var expected = Convert.FromHexString(reset.CodeHash);
        var actual = SHA256.HashData(Encoding.UTF8.GetBytes(code));
        if (!CryptographicOperations.FixedTimeEquals(expected, actual))
        {
            await resets.IncrementAttemptsAsync(reset.Id, cancellationToken);
            return false;
        }

        await users.SetVerifiedAsync(user.Id, clock.UtcNow, cancellationToken);
        await resets.DeleteAsync(reset.Id, cancellationToken);
        return true;
    }
}
