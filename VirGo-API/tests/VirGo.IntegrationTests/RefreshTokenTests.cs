using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace VirGo.IntegrationTests;

public sealed class RefreshTokenTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task RefreshRotatesTokenSlidesExpiryAndReplayRevokesTheSession()
    {
        using var client = factory.CreateClient();
        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "demo@virgo.mx",
            password = "VirGo-local-only-password"
        });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var loginJson = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var firstRefreshToken = loginJson.RootElement.GetProperty("refreshToken").GetString()!;
        var firstExpiry = loginJson.RootElement.GetProperty("refreshTokenExpiresAt").GetDateTime();

        using var refresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = firstRefreshToken });
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        using var refreshed = JsonDocument.Parse(await refresh.Content.ReadAsStringAsync());
        var root = refreshed.RootElement;
        var newAccessToken = root.GetProperty("accessToken").GetString()!;
        var secondRefreshToken = root.GetProperty("refreshToken").GetString()!;

        Assert.NotEqual(firstRefreshToken, secondRefreshToken);
        Assert.NotEqual(loginJson.RootElement.GetProperty("accessToken").GetString(), newAccessToken);
        Assert.True(root.GetProperty("refreshTokenExpiresAt").GetDateTime() > firstExpiry);
        Assert.Equal("Bearer", root.GetProperty("tokenType").GetString());
        Assert.Equal(900, root.GetProperty("expiresIn").GetInt32());
        foreach (var property in new[] { "id", "name", "email", "role" })
            Assert.True(root.GetProperty("user").TryGetProperty(property, out _), property);

        using var secure = new HttpRequestMessage(HttpMethod.Get, "/api/v1/_diagnostics/secure");
        secure.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", newAccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(secure)).StatusCode);

        using var replay = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = firstRefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Equal("application/problem+json", replay.Content.Headers.ContentType?.MediaType);

        using var latestTokenAfterReplay = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = secondRefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, latestTokenAfterReplay.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("too-long")]
    public async Task RefreshRejectsMissingOrOversizedTokenAsProblemDetails(string? value)
    {
        using var client = factory.CreateClient();
        var payload = value == "too-long" ? new string('x', 129) : value;

        using var response = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = payload });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task RefreshRejectsUnknownTokenAsUnauthorizedProblemDetails()
    {
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = "unknown-refresh-token" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task LogoutRevokesTheRefreshToken()
    {
        using var client = factory.CreateClient();
        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "demo@virgo.mx",
            password = "VirGo-local-only-password"
        });
        using var loginJson = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var accessToken = loginJson.RootElement.GetProperty("accessToken").GetString()!;
        var refreshToken = loginJson.RootElement.GetProperty("refreshToken").GetString()!;
        using var logout = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
        logout.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

        using var logoutResponse = await client.SendAsync(logout);
        using var refresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });

        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        Assert.Equal("application/problem+json", refresh.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task AccountDeletionRevokesTheRefreshToken()
    {
        using var client = factory.CreateClient();
        var email = $"refresh-delete-{Guid.NewGuid():N}@virgo.test";
        const string password = "Password-Segura-1";
        using var register = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            name = "Cuenta para refresh",
            email,
            password,
            phone = "+524421234567"
        });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        using var loginJson = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var accessToken = loginJson.RootElement.GetProperty("accessToken").GetString()!;
        var refreshToken = loginJson.RootElement.GetProperty("refreshToken").GetString()!;
        using var delete = new HttpRequestMessage(HttpMethod.Delete, "/api/v1/users/me");
        delete.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        using var deleted = await client.SendAsync(delete);

        using var refresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }
}
