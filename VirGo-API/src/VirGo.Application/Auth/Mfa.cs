using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using VirGo.Application.Abstractions;
using VirGo.Application.Email;
using VirGo.Application.Jobs;
using VirGo.Domain.Auth;

namespace VirGo.Application.Auth;

/// <summary>Spec 113: para qué se pidió el código.</summary>
public static class MfaPurposes
{
    public const string Login = "login";
    public const string Enable = "enable";
}

/// <summary>
/// Reto de verificación en dos pasos. Solo guarda el hash del token y del código; nunca sus valores.
/// Hay como máximo un reto por usuario y propósito.
/// </summary>
public sealed record MfaChallenge(
    string Id,
    string UserId,
    string Purpose,
    string TokenHash,
    string CodeHash,
    int Attempts,
    int Resends,
    DateTime LastSentAt,
    DateTime ExpiresAt,
    DateTime CreatedAt);

public interface IMfaChallengeRepository
{
    /// <summary>Guarda el reto y borra el anterior del mismo usuario y propósito.</summary>
    Task ReplaceAsync(MfaChallenge challenge, CancellationToken cancellationToken = default);

    Task<MfaChallenge?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default);

    Task<MfaChallenge?> FindAsync(string userId, string purpose, CancellationToken cancellationToken = default);

    /// <summary>Suma un intento fallido de forma atómica. Devuelve el total, o null si el reto ya no existe.</summary>
    Task<int?> IncrementAttemptsAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cambia el código si quedan reenvíos y el último envío fue en o antes de <paramref name="sentNoLaterThan"/>.
    /// Es atómico: dos reenvíos simultáneos no pasan los dos.
    /// </summary>
    Task<bool> TryRenewCodeAsync(
        string id,
        string codeHash,
        DateTime sentAt,
        DateTime expiresAt,
        int maxResends,
        DateTime sentNoLaterThan,
        CancellationToken cancellationToken = default);

    /// <summary>Borra el reto. Devuelve false si ya no existía (otro proceso lo usó).</summary>
    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default);
}

public sealed record MfaLoginChallenge(string MfaToken, int ExpiresInSeconds);

public enum MfaVerifyFailure
{
    InvalidToken,
    InvalidCode,
    TooManyAttempts
}

public sealed record MfaVerifyOutcome(LoginResult? Result, MfaVerifyFailure? Failure);

public enum MfaResendResult
{
    Sent,
    InvalidToken,
    Throttled
}

public enum MfaEnableResult
{
    Sent,
    Throttled,
    NotFound
}

public enum MfaConfirmResult
{
    Enabled,
    InvalidCode,
    TooManyAttempts
}

public enum MfaDisableResult
{
    Disabled,
    InvalidPassword,
    NotFound
}

/// <summary>Crea la sesión y los tokens de un usuario ya autenticado (spec 003 y 113).</summary>
public sealed class SessionIssuer(
    ISessionRepository sessions,
    ITokenService tokenService,
    IRefreshTokenGenerator refreshTokenGenerator,
    IClock clock)
{
    private const int RefreshTokenDays = 30;
    private const int PurgeGraceDays = 7;

    public async Task<LoginResult> IssueAsync(User user, CancellationToken cancellationToken = default)
    {
        var now = clock.UtcNow;
        var refreshToken = refreshTokenGenerator.Create();
        var session = new Session
        {
            Id = Guid.NewGuid().ToString("D"),
            UserId = user.Id,
            TokenHash = refreshTokenGenerator.Hash(refreshToken),
            CreatedAt = now,
            ExpiresAt = now.AddDays(RefreshTokenDays),
            PurgeAt = now.AddDays(RefreshTokenDays + PurgeGraceDays)
        };
        await sessions.AddAsync(session, cancellationToken);
        return new LoginResult(tokenService.CreateAccessToken(user, session, now), refreshToken, session.ExpiresAt, user);
    }
}

/// <summary>
/// Spec 113: verificación en dos pasos por correo. Es opcional: solo aplica a quien la activa.
/// Los códigos son de 6 dígitos, vencen en 10 minutos, se usan una vez y admiten 5 intentos.
/// </summary>
public sealed class MfaHandler(
    IUserRepository users,
    IMfaChallengeRepository challenges,
    IPasswordHasher passwordHasher,
    SessionIssuer sessionIssuer,
    IJobPublisher jobs,
    IClock clock)
{
    public const int CodeLifetimeMinutes = 10;
    public const int MaxAttempts = 5;
    public const int MaxResends = 3;
    public const int MaxTokenLength = 128;
    public static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(CodeLifetimeMinutes);

    public static bool IsWellFormedCode(string? code) =>
        code is { Length: 6 } && code.All(char.IsAsciiDigit);

    public async Task<MfaLoginChallenge> StartLoginAsync(User user, CancellationToken cancellationToken = default)
    {
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        await StartAsync(user, MfaPurposes.Login, HashToken(token), cancellationToken);
        return new MfaLoginChallenge(token, (int)CodeLifetime.TotalSeconds);
    }

    public async Task<MfaVerifyOutcome> VerifyAsync(string mfaToken, string code, CancellationToken cancellationToken = default)
    {
        var challenge = await FindLiveByTokenAsync(mfaToken, cancellationToken);
        if (challenge is null) return new(null, MfaVerifyFailure.InvalidToken);

        var check = await CheckCodeAsync(challenge, code, cancellationToken);
        if (check is not null) return new(null, check);

        // Un solo uso: si otro proceso ya lo borró, este intento no inicia sesión.
        if (!await challenges.DeleteAsync(challenge.Id, cancellationToken)) return new(null, MfaVerifyFailure.InvalidToken);
        var user = await users.FindByIdAsync(challenge.UserId, cancellationToken);
        if (user is null) return new(null, MfaVerifyFailure.InvalidToken);
        return new(await sessionIssuer.IssueAsync(user, cancellationToken), null);
    }

    public async Task<MfaResendResult> ResendAsync(string mfaToken, CancellationToken cancellationToken = default)
    {
        var challenge = await FindLiveByTokenAsync(mfaToken, cancellationToken);
        if (challenge is null) return MfaResendResult.InvalidToken;
        var user = await users.FindByIdAsync(challenge.UserId, cancellationToken);
        if (user is null) return MfaResendResult.InvalidToken;

        var now = clock.UtcNow;
        var code = NewCode();
        var renewed = await challenges.TryRenewCodeAsync(
            challenge.Id,
            HashCode(challenge.Id, code),
            now,
            now.Add(CodeLifetime),
            MaxResends,
            now - ResendCooldown,
            cancellationToken);
        if (!renewed) return MfaResendResult.Throttled;

        await SendAsync(user, code, cancellationToken);
        return MfaResendResult.Sent;
    }

    public async Task<MfaEnableResult> StartEnableAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken);
        if (user is null) return MfaEnableResult.NotFound;

        var now = clock.UtcNow;
        var current = await challenges.FindAsync(userId, MfaPurposes.Enable, cancellationToken);
        if (current is not null && current.ExpiresAt > now && current.LastSentAt > now - ResendCooldown) return MfaEnableResult.Throttled;

        // El reto de activación no tiene token público; el hash aleatorio mantiene el índice único.
        await StartAsync(user, MfaPurposes.Enable, HashToken(Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32))), cancellationToken);
        return MfaEnableResult.Sent;
    }

    public async Task<MfaConfirmResult> ConfirmEnableAsync(string userId, string code, CancellationToken cancellationToken = default)
    {
        var challenge = await challenges.FindAsync(userId, MfaPurposes.Enable, cancellationToken);
        if (challenge is null || challenge.ExpiresAt <= clock.UtcNow) return MfaConfirmResult.InvalidCode;

        var check = await CheckCodeAsync(challenge, code, cancellationToken);
        if (check == MfaVerifyFailure.TooManyAttempts) return MfaConfirmResult.TooManyAttempts;
        if (check is not null) return MfaConfirmResult.InvalidCode;
        if (!await challenges.DeleteAsync(challenge.Id, cancellationToken)) return MfaConfirmResult.InvalidCode;

        await users.SetMfaEnabledAsync(userId, true, clock.UtcNow, cancellationToken);
        return MfaConfirmResult.Enabled;
    }

    public async Task<MfaDisableResult> DisableAsync(string userId, string password, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken);
        if (user is null) return MfaDisableResult.NotFound;
        if (!passwordHasher.Verify(user, user.PasswordHash, password)) return MfaDisableResult.InvalidPassword;

        await users.SetMfaEnabledAsync(userId, false, clock.UtcNow, cancellationToken);
        var pending = await challenges.FindAsync(userId, MfaPurposes.Login, cancellationToken);
        if (pending is not null) await challenges.DeleteAsync(pending.Id, cancellationToken);
        return MfaDisableResult.Disabled;
    }

    private async Task StartAsync(User user, string purpose, string tokenHash, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var id = Guid.NewGuid().ToString("D");
        var code = NewCode();
        await challenges.ReplaceAsync(
            new MfaChallenge(id, user.Id, purpose, tokenHash, HashCode(id, code), 0, 0, now, now.Add(CodeLifetime), now),
            cancellationToken);
        await SendAsync(user, code, cancellationToken);
    }

    private async Task<MfaChallenge?> FindLiveByTokenAsync(string? mfaToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(mfaToken) || mfaToken.Length > MaxTokenLength) return null;
        var challenge = await challenges.FindByTokenHashAsync(HashToken(mfaToken), cancellationToken);
        if (challenge is null || challenge.Purpose != MfaPurposes.Login) return null;
        if (challenge.ExpiresAt > clock.UtcNow) return challenge;

        await challenges.DeleteAsync(challenge.Id, cancellationToken);
        return null;
    }

    /// <summary>Null si el código es correcto; si no, el motivo. Al quinto fallo el reto se invalida.</summary>
    private async Task<MfaVerifyFailure?> CheckCodeAsync(MfaChallenge challenge, string code, CancellationToken cancellationToken)
    {
        if (challenge.Attempts >= MaxAttempts)
        {
            await challenges.DeleteAsync(challenge.Id, cancellationToken);
            return MfaVerifyFailure.TooManyAttempts;
        }

        var expected = Convert.FromHexString(challenge.CodeHash);
        var actual = Convert.FromHexString(HashCode(challenge.Id, code));
        if (CryptographicOperations.FixedTimeEquals(expected, actual)) return null;

        var attempts = await challenges.IncrementAttemptsAsync(challenge.Id, cancellationToken);
        if (attempts is null) return MfaVerifyFailure.InvalidToken;
        if (attempts >= MaxAttempts)
        {
            await challenges.DeleteAsync(challenge.Id, cancellationToken);
            return MfaVerifyFailure.TooManyAttempts;
        }

        return MfaVerifyFailure.InvalidCode;
    }

    private Task SendAsync(User user, string code, CancellationToken cancellationToken) =>
        jobs.PublishAsync(new JobMessage(
            JobTypes.EmailSend,
            new Dictionary<string, string>
            {
                ["template"] = EmailTemplates.MfaCode,
                ["to"] = user.Email,
                ["code"] = code,
                ["expiresInMinutes"] = CodeLifetimeMinutes.ToString(CultureInfo.InvariantCulture)
            }), cancellationToken);

    private static string NewCode() =>
        RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);

    internal static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    // El id del reto funciona como sal: el mismo código en dos retos da hashes distintos.
    private static string HashCode(string challengeId, string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(challengeId + ":" + code)));
}
