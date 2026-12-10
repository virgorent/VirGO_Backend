using Microsoft.Extensions.Configuration;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Application.Email;
using VirGo.Domain.Auth;
using VirGo.Infrastructure.Auth;
using VirGo.Infrastructure.Jobs;

namespace VirGo.UnitTests;

/// <summary>Spec 113: verificación en dos pasos por correo.</summary>
public sealed class MfaHandlerTests
{
    private const string DemoEmail = "demo@virgo.mx";
    private const string DemoPassword = "correct-password";

    private readonly TestClock clock = new(new DateTime(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc));
    private readonly InMemoryJobPublisher jobs = new();
    private readonly InMemoryMfaChallengeRepository challenges = new();
    private readonly InMemorySessionRepository sessions = new();
    private readonly InMemoryUserRepository users;
    private readonly MfaHandler mfa;
    private readonly LoginHandler login;

    public MfaHandlerTests()
    {
        var hasher = new IdentityPasswordHasher();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:DemoEmail"] = DemoEmail,
                ["Authentication:DemoPassword"] = DemoPassword
            })
            .Build();
        users = new InMemoryUserRepository(configuration, hasher, clock);
        var tokens = new TestTokenService();
        var refresh = new TestRefreshTokenGenerator();
        mfa = new MfaHandler(users, challenges, hasher, new SessionIssuer(sessions, tokens, refresh, clock), jobs, clock);
        login = new LoginHandler(users, sessions, hasher, tokens, refresh, clock, mfa);
    }

    [Fact]
    public async Task LoginWithoutMfaReturnsTokens()
    {
        var outcome = await login.HandleAsync(new LoginCommand(DemoEmail, DemoPassword));

        Assert.True(outcome.IsSuccess);
        Assert.Null(outcome.Mfa);
        Assert.Empty(jobs.Messages);
    }

    [Fact]
    public async Task LoginWithMfaReturnsChallengeAndEmailsCodeWithoutTokens()
    {
        await EnableMfaAsync();

        var outcome = await login.HandleAsync(new LoginCommand(DemoEmail, DemoPassword));

        Assert.False(outcome.IsSuccess);
        Assert.NotNull(outcome.Mfa);
        Assert.Equal(600, outcome.Mfa!.ExpiresInSeconds);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", outcome.Mfa.MfaToken);
        var message = jobs.Messages.Last();
        Assert.Equal(EmailTemplates.MfaCode, message.Data!["template"]);
        Assert.Equal(DemoEmail, message.Data!["to"]);
        Assert.Equal("10", message.Data!["expiresInMinutes"]);
        Assert.Matches("^[0-9]{6}$", message.Data!["code"]);
    }

    [Fact]
    public async Task WrongPasswordNeverStartsAChallenge()
    {
        await EnableMfaAsync();
        var sent = jobs.Messages.Count;

        var outcome = await login.HandleAsync(new LoginCommand(DemoEmail, "wrong-password"));

        Assert.Equal(LoginFailure.InvalidCredentials, outcome.Failure);
        Assert.Null(outcome.Mfa);
        Assert.Equal(sent, jobs.Messages.Count);
    }

    [Fact]
    public async Task CorrectCodeIssuesTokensOnlyOnce()
    {
        var token = await StartLoginAsync();
        var code = LastCode();

        var first = await mfa.VerifyAsync(token, code);
        var second = await mfa.VerifyAsync(token, code);

        Assert.NotNull(first.Result);
        Assert.Equal("test-access-token", first.Result!.AccessToken);
        Assert.Equal(MfaVerifyFailure.InvalidToken, second.Failure);
    }

    [Fact]
    public async Task WrongCodeIsRejectedAndFifthFailureInvalidatesTheChallenge()
    {
        var token = await StartLoginAsync();
        var code = LastCode();
        var wrong = code == "000000" ? "111111" : "000000";

        for (var attempt = 1; attempt < MfaHandler.MaxAttempts; attempt++)
        {
            Assert.Equal(MfaVerifyFailure.InvalidCode, (await mfa.VerifyAsync(token, wrong)).Failure);
        }

        Assert.Equal(MfaVerifyFailure.TooManyAttempts, (await mfa.VerifyAsync(token, wrong)).Failure);
        Assert.Equal(MfaVerifyFailure.InvalidToken, (await mfa.VerifyAsync(token, code)).Failure);
    }

    [Fact]
    public async Task ExpiredOrUnknownTokenIsRejected()
    {
        var token = await StartLoginAsync();
        var code = LastCode();

        Assert.Equal(MfaVerifyFailure.InvalidToken, (await mfa.VerifyAsync("not-a-real-token", code)).Failure);
        clock.UtcNow = clock.UtcNow.AddMinutes(MfaHandler.CodeLifetimeMinutes).AddSeconds(1);
        Assert.Equal(MfaVerifyFailure.InvalidToken, (await mfa.VerifyAsync(token, code)).Failure);
    }

    [Fact]
    public async Task ResendWaitsAMinuteAndStopsAfterThree()
    {
        var token = await StartLoginAsync();

        Assert.Equal(MfaResendResult.Throttled, await mfa.ResendAsync(token));
        for (var resend = 0; resend < MfaHandler.MaxResends; resend++)
        {
            clock.UtcNow = clock.UtcNow.AddSeconds(61);
            Assert.Equal(MfaResendResult.Sent, await mfa.ResendAsync(token));
        }

        clock.UtcNow = clock.UtcNow.AddSeconds(61);
        Assert.Equal(MfaResendResult.Throttled, await mfa.ResendAsync(token));
        Assert.Equal(MfaResendResult.InvalidToken, await mfa.ResendAsync("not-a-real-token"));
    }

    [Fact]
    public async Task ResendReplacesTheCode()
    {
        var token = await StartLoginAsync();
        var oldCode = LastCode();
        clock.UtcNow = clock.UtcNow.AddSeconds(61);
        Assert.Equal(MfaResendResult.Sent, await mfa.ResendAsync(token));
        var newCode = LastCode();

        if (oldCode != newCode)
        {
            Assert.Equal(MfaVerifyFailure.InvalidCode, (await mfa.VerifyAsync(token, oldCode)).Failure);
        }
        Assert.NotNull((await mfa.VerifyAsync(token, newCode)).Result);
    }

    [Fact]
    public async Task EnableRequiresTheEmailedCode()
    {
        var user = await DemoAsync();

        Assert.Equal(MfaEnableResult.Sent, await mfa.StartEnableAsync(user.Id));
        Assert.Equal(MfaEnableResult.Throttled, await mfa.StartEnableAsync(user.Id));
        var code = LastCode();
        var wrong = code == "000000" ? "111111" : "000000";

        Assert.Equal(MfaConfirmResult.InvalidCode, await mfa.ConfirmEnableAsync(user.Id, wrong));
        Assert.False((await DemoAsync()).MfaEnabled);
        Assert.Equal(MfaConfirmResult.Enabled, await mfa.ConfirmEnableAsync(user.Id, code));
        Assert.True((await DemoAsync()).MfaEnabled);
    }

    [Fact]
    public async Task ConfirmWithoutARequestedCodeFails()
    {
        var user = await DemoAsync();

        Assert.Equal(MfaConfirmResult.InvalidCode, await mfa.ConfirmEnableAsync(user.Id, "123456"));
        Assert.Equal(MfaEnableResult.NotFound, await mfa.StartEnableAsync(Guid.NewGuid().ToString("D")));
    }

    [Fact]
    public async Task DisableRequiresThePassword()
    {
        await EnableMfaAsync();
        var user = await DemoAsync();

        Assert.Equal(MfaDisableResult.InvalidPassword, await mfa.DisableAsync(user.Id, "wrong-password"));
        Assert.True((await DemoAsync()).MfaEnabled);
        Assert.Equal(MfaDisableResult.Disabled, await mfa.DisableAsync(user.Id, DemoPassword));
        Assert.False((await DemoAsync()).MfaEnabled);
        Assert.True((await login.HandleAsync(new LoginCommand(DemoEmail, DemoPassword))).IsSuccess);
    }

    [Fact]
    public void CodesMustBeSixAsciiDigits()
    {
        Assert.True(MfaHandler.IsWellFormedCode("012345"));
        Assert.False(MfaHandler.IsWellFormedCode("12345"));
        Assert.False(MfaHandler.IsWellFormedCode("12345a"));
        Assert.False(MfaHandler.IsWellFormedCode("١٢٣٤٥٦"));
        Assert.False(MfaHandler.IsWellFormedCode(null));
    }

    [Fact]
    public void MfaEmailUsesTheAgreedText()
    {
        var message = EmailTemplates.Build(EmailTemplates.MfaCode, DemoEmail, "123456", 10);

        Assert.StartsWith(
            "Tu código de acceso a VirGo es 123456. Vence en 10 minutos. Si no fuiste tú, cambia tu contraseña.",
            message.TextBody,
            StringComparison.Ordinal);
        Assert.True(EmailTemplates.IsKnown(EmailTemplates.MfaCode));
    }

    private async Task<User> DemoAsync() => (await users.FindByEmailAsync(DemoEmail))!;

    private async Task EnableMfaAsync()
    {
        var user = await DemoAsync();
        await users.SetMfaEnabledAsync(user.Id, true, clock.UtcNow);
    }

    private async Task<string> StartLoginAsync()
    {
        await EnableMfaAsync();
        var outcome = await login.HandleAsync(new LoginCommand(DemoEmail, DemoPassword));
        return outcome.Mfa!.MfaToken;
    }

    private string LastCode() => jobs.Messages.Last().Data!["code"];

    private sealed class TestClock(DateTime utcNow) : IClock
    {
        public DateTime UtcNow { get; set; } = utcNow;
    }

    private sealed class TestTokenService : ITokenService
    {
        public string CreateAccessToken(User user, Session session, DateTime utcNow) => "test-access-token";
    }

    private sealed class TestRefreshTokenGenerator : IRefreshTokenGenerator
    {
        public string Create() => Guid.NewGuid().ToString("N");

        public string Hash(string token) => $"hash:{token}";
    }
}
