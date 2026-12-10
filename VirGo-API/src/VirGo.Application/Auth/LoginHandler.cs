using VirGo.Application.Abstractions;
using VirGo.Domain.Auth;

namespace VirGo.Application.Auth;

public sealed class LoginHandler
{
    private const int LockoutThreshold = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    private readonly IUserRepository users;
    private readonly IPasswordHasher passwordHasher;
    private readonly SessionIssuer sessionIssuer;
    private readonly MfaHandler? mfa;
    private readonly IClock clock;
    private readonly User fakeUser;

    public LoginHandler(
        IUserRepository users,
        ISessionRepository sessions,
        IPasswordHasher passwordHasher,
        ITokenService tokenService,
        IRefreshTokenGenerator refreshTokenGenerator,
        IClock clock,
        MfaHandler? mfa = null)
    {
        this.users = users;
        this.passwordHasher = passwordHasher;
        sessionIssuer = new SessionIssuer(sessions, tokenService, refreshTokenGenerator, clock);
        this.mfa = mfa;
        this.clock = clock;
        fakeUser = new User
        {
            Id = "00000000-0000-0000-0000-000000000000",
            Name = "Invalid user",
            Email = "invalid@example.invalid",
            Phone = "0000000000",
            PasswordHash = string.Empty,
            Role = UserRole.Client,
            CreatedAt = DateTime.UnixEpoch,
            UpdatedAt = DateTime.UnixEpoch
        };
        fakeUser.PasswordHash = passwordHasher.Hash(fakeUser, "invalid-login-password");
    }

    public async Task<LoginOutcome> HandleAsync(LoginCommand command, CancellationToken cancellationToken = default)
    {
        var email = command.Email.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(command.Password))
        {
            return new(null, LoginFailure.InvalidRequest);
        }

        var user = await users.FindByEmailAsync(email, cancellationToken);
        if (user is null)
        {
            passwordHasher.Verify(fakeUser, fakeUser.PasswordHash, command.Password);
            return new(null, LoginFailure.InvalidCredentials);
        }

        var now = clock.UtcNow;
        if (user.LockoutEndsAt is { } lockoutEndsAt)
        {
            if (lockoutEndsAt > now)
            {
                return new(null, LoginFailure.LockedOut, RetryAfterSeconds(lockoutEndsAt, now));
            }

            await users.ResetLoginFailuresAsync(user.Id, now, cancellationToken);
            user.FailedLoginCount = 0;
            user.LockoutEndsAt = null;
        }

        if (!passwordHasher.Verify(user, user.PasswordHash, command.Password))
        {
            await users.RecordFailedLoginAsync(
                user.Id,
                now,
                LockoutThreshold,
                LockoutDuration,
                cancellationToken);
            return new(null, LoginFailure.InvalidCredentials);
        }

        if (user.FailedLoginCount > 0 || user.LockoutEndsAt is not null)
        {
            await users.ResetLoginFailuresAsync(user.Id, now, cancellationToken);
        }

        if (user.MfaEnabled)
        {
            // Spec 113: con la verificación en dos pasos activa no se entregan tokens hasta validar el código.
            if (mfa is null) throw new InvalidOperationException("MFA is enabled for the user but MfaHandler is not configured.");
            return new(null, null, null, await mfa.StartLoginAsync(user, cancellationToken));
        }

        return new(await sessionIssuer.IssueAsync(user, cancellationToken), null);
    }

    private static int RetryAfterSeconds(DateTime lockoutEndsAt, DateTime now) =>
        Math.Max(1, (int)Math.Ceiling((lockoutEndsAt - now).TotalSeconds));
}
