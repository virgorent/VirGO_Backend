using Microsoft.Extensions.Configuration;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Application.Email;
using VirGo.Infrastructure.Auth;
using VirGo.Infrastructure.Jobs;

namespace VirGo.UnitTests;

/// <summary>Spec 112: reenviar el código de verificación del correo.</summary>
public sealed class EmailVerificationResendTests
{
    private const string DemoEmail = "demo@virgo.mx";

    private readonly TestClock clock = new(new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc));
    private readonly InMemoryJobPublisher jobs = new();
    private readonly InMemoryUserRepository users;
    private readonly PasswordRecoveryHandler handler;

    public EmailVerificationResendTests()
    {
        var hasher = new IdentityPasswordHasher();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Authentication:DemoEmail"] = DemoEmail })
            .Build();
        users = new InMemoryUserRepository(configuration, hasher, clock);
        handler = new PasswordRecoveryHandler(
            users,
            new InMemoryPasswordResetRepository(),
            new InMemorySessionRepository(),
            hasher,
            jobs,
            clock);
    }

    [Fact]
    public async Task UnverifiedAccountGetsAVerificationEmail()
    {
        await handler.ResendVerificationAsync(" Demo@VirGo.mx ");

        var message = Assert.Single(jobs.Messages);
        Assert.Equal(EmailTemplates.EmailVerification, message.Data!["template"]);
        Assert.Equal(DemoEmail, message.Data!["to"]);
        Assert.Matches("^[0-9]{6}$", message.Data!["code"]);
    }

    [Fact]
    public async Task UnknownOrVerifiedAccountsGetNothing()
    {
        await handler.ResendVerificationAsync("missing@virgo.mx");
        var demo = await users.FindByEmailAsync(DemoEmail);
        await users.SetVerifiedAsync(demo!.Id, clock.UtcNow);
        await handler.ResendVerificationAsync(DemoEmail);

        Assert.Empty(jobs.Messages);
    }

    [Fact]
    public async Task SecondRequestWithinAMinuteIsIgnored()
    {
        await handler.ResendVerificationAsync(DemoEmail);
        clock.UtcNow = clock.UtcNow.AddSeconds(30);
        await handler.ResendVerificationAsync(DemoEmail);
        Assert.Single(jobs.Messages);

        clock.UtcNow = clock.UtcNow.AddSeconds(31);
        await handler.ResendVerificationAsync(DemoEmail);
        Assert.Equal(2, jobs.Messages.Count);
    }

    private sealed class TestClock(DateTime utcNow) : IClock
    {
        public DateTime UtcNow { get; set; } = utcNow;
    }
}
