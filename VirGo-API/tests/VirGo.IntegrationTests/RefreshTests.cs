using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Domain.Auth;
using Xunit;

namespace VirGo.IntegrationTests;

// Spec 013: renovar la sesión con el refresh token y rotarlo en cada uso.
public sealed class RefreshTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "Strong-password-123";

    [Fact]
    public async Task RefreshReturnsNewTokensWithTheLoginShape()
    {
        var (_, login) = await LoginNewUserAsync();
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = login.RefreshToken });
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = body.RootElement;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Bearer", root.GetProperty("tokenType").GetString());
        Assert.Equal(900, root.GetProperty("expiresIn").GetInt32());
        Assert.NotEqual(login.RefreshToken, root.GetProperty("refreshToken").GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("accessToken").GetString()));
        Assert.Equal("client", root.GetProperty("user").GetProperty("role").GetString());
        Assert.True(root.TryGetProperty("refreshTokenExpiresAt", out _));

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", root.GetProperty("accessToken").GetString());
        using var me = await client.GetAsync("/api/v1/users/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task ARotatedTokenCannotBeReused()
    {
        var (_, login) = await LoginNewUserAsync();
        using var client = factory.CreateClient();

        using var first = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = login.RefreshToken });
        using var reused = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = login.RefreshToken });

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, reused.StatusCode);
        Assert.Equal("application/problem+json", reused.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task RefreshAfterLogoutIs401()
    {
        var (client, login) = await LoginNewUserAsync();
        using var logout = await client.PostAsync("/api/v1/auth/logout", null);

        using var anonymous = factory.CreateClient();
        using var response = await anonymous.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = login.RefreshToken });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ExpiredSessionIs401()
    {
        using var scope = factory.Services.CreateScope();
        var generator = scope.ServiceProvider.GetRequiredService<IRefreshTokenGenerator>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var (_, login) = await LoginNewUserAsync();
        var token = generator.Create();
        await scope.ServiceProvider.GetRequiredService<ISessionRepository>().AddAsync(new Session
        {
            Id = Guid.NewGuid().ToString("D"),
            UserId = login.UserId,
            TokenHash = generator.Hash(token),
            CreatedAt = clock.UtcNow.AddDays(-31),
            ExpiresAt = clock.UtcNow.AddMinutes(-1),
            PurgeAt = clock.UtcNow.AddDays(6)
        });
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = token });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task UnknownTokenIs401()
    {
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = "no-existe-" + Guid.NewGuid().ToString("N") });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task MissingTokenIs400(string? refreshToken)
    {
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });
        await AssertFieldErrorAsync(response);
    }

    [Fact]
    public async Task VeryLongTokenIs400NotServerError()
    {
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = new string('a', 1500) });
        await AssertFieldErrorAsync(response);
    }

    private static async Task AssertFieldErrorAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty("refreshToken", out _));
    }

    private sealed record LoginTokens(string UserId, string RefreshToken);

    private async Task<(HttpClient Client, LoginTokens Login)> LoginNewUserAsync()
    {
        var email = $"refresh-{Guid.NewGuid():N}@virgo.mx";
        string userId;
        using (var scope = factory.Services.CreateScope())
        {
            var clock = scope.ServiceProvider.GetRequiredService<IClock>();
            var user = new User
            {
                Id = Guid.NewGuid().ToString("D"), Name = "Refresh", Email = email, Phone = "+524421234567",
                PasswordHash = string.Empty, Role = UserRole.Client, CreatedAt = clock.UtcNow, UpdatedAt = clock.UtcNow
            };
            user.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Hash(user, Password);
            await scope.ServiceProvider.GetRequiredService<IUserRepository>().AddAsync(user);
            userId = user.Id;
        }

        var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password });
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", json.RootElement.GetProperty("accessToken").GetString());
        return (client, new LoginTokens(userId, json.RootElement.GetProperty("refreshToken").GetString()!));
    }
}
