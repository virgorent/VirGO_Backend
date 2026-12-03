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

// Hallazgos de la revisión de Rafa en #80: chat con proveedores en memoria y borrado completo de lo nuevo.
public sealed class ReviewFollowUpTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "Strong-password-123";
    private static readonly string[] Zones = ["Centro"];

    [Fact]
    public async Task ClientCanChatWithAPublishedProviderInMemory()
    {
        var (provider, _) = await NewUserAsync(UserRole.Provider);
        var providerId = await PublishProviderAsync(provider);
        var (client, _) = await NewUserAsync(UserRole.Client);

        using var start = await client.PostAsJsonAsync("/api/v1/conversations", new { target = new { type = "provider", id = providerId }, text = "Hola, ¿tienen fecha libre?" });
        using var inbox = await provider.GetAsync("/api/v1/conversations");
        using var inboxBody = JsonDocument.Parse(await inbox.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Created, start.StatusCode);
        Assert.Equal(1, inboxBody.RootElement.GetProperty("data").GetArrayLength());
    }

    [Fact]
    public async Task DeletingAProviderRemovesProfileFavoritesAndChats()
    {
        var (provider, providerUser) = await NewUserAsync(UserRole.Provider);
        var providerId = await PublishProviderAsync(provider);
        var (client, _) = await NewUserAsync(UserRole.Client);
        using var start = await client.PostAsJsonAsync("/api/v1/conversations", new { target = new { type = "provider", id = providerId }, text = "Hola" });
        using var favorite = await client.PostAsJsonAsync("/api/v1/favorites", new { targetType = "provider", targetId = providerId });

        using var delete = await provider.DeleteAsync("/api/v1/users/me");
        using var detail = await factory.CreateClient().GetAsync($"/api/v1/providers/{providerId}");
        using var inbox = await client.GetAsync("/api/v1/conversations");
        using var inboxBody = JsonDocument.Parse(await inbox.Content.ReadAsStringAsync());
        using var favorites = await client.GetAsync("/api/v1/favorites");
        using var favoritesBody = JsonDocument.Parse(await favorites.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Created, start.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);
        Assert.Equal(0, inboxBody.RootElement.GetProperty("data").GetArrayLength());
        Assert.DoesNotContain(favoritesBody.RootElement.GetProperty("data").EnumerateArray(), item => item.GetProperty("targetId").GetString() == providerId);
        using var scope = factory.Services.CreateScope();
        Assert.Null(await scope.ServiceProvider.GetRequiredService<IUserRepository>().FindByIdAsync(providerUser.Id));
    }

    private static async Task<string> PublishProviderAsync(HttpClient provider)
    {
        using var created = await provider.PostAsJsonAsync("/api/v1/providers", new
        {
            businessName = "Sonido Fiesta",
            category = "Música",
            description = "DJ y sonido profesional para bodas y XV años.",
            pricing = "per_event",
            responseTime = "1 h",
            zones = Zones,
            packages = new[] { new { name = "Básico", price = 8000m, includes = "Incluye mesas" } }
        });
        using var body = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        using var publish = await provider.PatchAsJsonAsync("/api/v1/providers/me", new
        {
            status = "published",
            gallery = new[] { new { url = "https://example.test/a.jpg", order = 1 } }
        });
        Assert.Equal(HttpStatusCode.OK, publish.StatusCode);
        return body.RootElement.GetProperty("id").GetString()!;
    }

    private async Task<(HttpClient Client, User User)> NewUserAsync(UserRole role)
    {
        var email = $"seguimiento-{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@virgo.mx";
        User user;
        using (var scope = factory.Services.CreateScope())
        {
            var clock = scope.ServiceProvider.GetRequiredService<IClock>();
            user = new User
            {
                Id = Guid.NewGuid().ToString("D"), Name = "Seguimiento", Email = email, Phone = "+524421234567",
                PasswordHash = string.Empty, Role = role, CreatedAt = clock.UtcNow, UpdatedAt = clock.UtcNow
            };
            user.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Hash(user, Password);
            await scope.ServiceProvider.GetRequiredService<IUserRepository>().AddAsync(user);
        }

        var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password });
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", json.RootElement.GetProperty("accessToken").GetString());
        return (client, user);
    }
}
