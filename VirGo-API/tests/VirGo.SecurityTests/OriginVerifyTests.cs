using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using VirGo.Api.Middleware;
using Xunit;

namespace VirGo.SecurityTests;

/// <summary>908: sin RequireOriginVerify (valor por defecto) la API se comporta igual que antes.</summary>
public sealed class OriginVerifyDisabledTests(SecurityApiFactory factory) : IClassFixture<SecurityApiFactory>
{
    [Fact]
    public async Task RequestWithoutHeaderIsAllowedWhenNotRequired()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/venues");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}

public sealed class OriginVerifyRequiredTests(OriginVerifyApiFactory factory) : IClassFixture<OriginVerifyApiFactory>
{
    [Fact]
    public async Task MissingHeaderIsForbidden()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/venues");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task WrongHeaderIsForbidden()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/venues");
        request.Headers.Add(OriginVerifyMiddleware.HeaderName, "not-the-secret");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CorrectHeaderIsAllowed()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/venues");
        request.Headers.Add(OriginVerifyMiddleware.HeaderName, OriginVerifyApiFactory.Secret);
        request.Headers.Add(OriginVerifyMiddleware.ViewerAddressHeader, "203.0.113.10:4123");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task HealthIsExempt()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}

public sealed class OriginVerifyParsingTests
{
    [Theory]
    [InlineData("secret-value", "secret-value", true)]
    [InlineData("secret-valuX", "secret-value", false)]
    [InlineData("secret", "secret-value", false)]
    [InlineData("", "secret-value", false)]
    [InlineData("secret-value", "", false)]
    [InlineData("secret-value", null, false)]
    public void IsTrustedComparesExactly(string received, string? secret, bool expected) =>
        Assert.Equal(expected, OriginVerifyMiddleware.IsTrusted(received, secret));

    [Theory]
    [InlineData("203.0.113.10:4123", "203.0.113.10")]
    [InlineData("2001:db8::1:4123", "2001:db8::1")]
    [InlineData("[2001:db8::1]:4123", "2001:db8::1")]
    public void ViewerAddressIsParsed(string header, string expected)
    {
        Assert.True(OriginVerifyMiddleware.TryParseViewerAddress(header, out var address));
        Assert.Equal(IPAddress.Parse(expected), address);
    }

    [Theory]
    [InlineData("")]
    [InlineData("203.0.113.10")]
    [InlineData("not-an-ip:80")]
    [InlineData("203.0.113.10:port")]
    public void InvalidViewerAddressIsIgnored(string header) =>
        Assert.False(OriginVerifyMiddleware.TryParseViewerAddress(header, out _));
}

public sealed class OriginVerifyApiFactory : WebApplicationFactory<Program>
{
    public const string Secret = "testing-only-origin-verify-secret";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("RateLimiting:PermitLimit", "1000");
        builder.UseSetting("Jwt:SigningKey", "TestingOnlySigningKeyMustBeAtLeast32Characters");
        builder.UseSetting("Security:RequireOriginVerify", "true");
        builder.UseSetting("Security:OriginVerifySecret", Secret);
    }
}
