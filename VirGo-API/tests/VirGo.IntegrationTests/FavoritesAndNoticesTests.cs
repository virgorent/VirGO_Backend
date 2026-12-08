using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Application.Jobs;
using VirGo.Application.Marketplace;
using VirGo.Domain.Auth;
using VirGo.Domain.Marketplace;
using VirGo.Domain.Notifications;
using VirGo.Infrastructure;
using Xunit;

namespace VirGo.IntegrationTests;

public sealed class FavoritesAndNoticesTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string DemoVenueId = "11111111-1111-4111-8111-111111111111";

    [Fact]
    public async Task FavoritesUseMobileShapePaginationAndUniqueIndexConflict()
    {
        var (client, _) = await NewUserAsync(UserRole.Client);
        using (client)
        {
            var providerId = Guid.NewGuid().ToString("D");
            factory.Services.GetRequiredService<InMemoryFavoriteProviderLookup>()
                .AddPublished(providerId, new FavoriteTarget("Proveedor Demo", "https://example.test/provider.jpg", 4.7m));

            using var venueResponse = await client.PostAsJsonAsync("/api/v1/favorites", new
            {
                targetType = "venue",
                targetId = DemoVenueId,
                name = "Nombre manipulado",
                photoUrl = "",
                rating = 0
            });
            using var providerResponse = await client.PostAsJsonAsync("/api/v1/favorites", new
            {
                targetType = "provider",
                targetId = providerId
            });
            Assert.Equal(HttpStatusCode.Created, venueResponse.StatusCode);
            Assert.Equal(HttpStatusCode.Created, providerResponse.StatusCode);

            using var venueJson = JsonDocument.Parse(await venueResponse.Content.ReadAsStringAsync());
            Assert.Equal("VirGo Demo Venue", venueJson.RootElement.GetProperty("name").GetString());
            Assert.Equal("venue", venueJson.RootElement.GetProperty("targetType").GetString());

            using var duplicate = await client.PostAsJsonAsync("/api/v1/favorites", new
            {
                targetType = "venue",
                targetId = DemoVenueId
            });
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

            using var first = await client.GetAsync("/api/v1/favorites?pageSize=1");
            using var firstJson = JsonDocument.Parse(await first.Content.ReadAsStringAsync());
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
            Assert.Single(firstJson.RootElement.GetProperty("data").EnumerateArray());
            Assert.True(firstJson.RootElement.GetProperty("page").GetProperty("hasMore").GetBoolean());
            Assert.Equal(1, firstJson.RootElement.GetProperty("page").GetProperty("number").GetInt32());
            Assert.Equal(1, firstJson.RootElement.GetProperty("page").GetProperty("size").GetInt32());
            Assert.True(firstJson.RootElement.GetProperty("data")[0].TryGetProperty("targetType", out _));
            Assert.True(firstJson.RootElement.GetProperty("data")[0].TryGetProperty("targetId", out _));
            Assert.False(firstJson.RootElement.GetProperty("data")[0].TryGetProperty("id", out _));

            using var second = await client.GetAsync("/api/v1/favorites?pageSize=1&page=2");
            using var secondJson = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
            Assert.Single(secondJson.RootElement.GetProperty("data").EnumerateArray());
            Assert.False(secondJson.RootElement.GetProperty("page").GetProperty("hasMore").GetBoolean());

            using var defaultPage = await client.GetAsync("/api/v1/favorites");
            using var defaultPageJson = JsonDocument.Parse(await defaultPage.Content.ReadAsStringAsync());
            Assert.Equal(1, defaultPageJson.RootElement.GetProperty("page").GetProperty("number").GetInt32());
            Assert.Equal(100, defaultPageJson.RootElement.GetProperty("page").GetProperty("size").GetInt32());

            var owner = await NewUserAsync(UserRole.Owner);
            using var ownerClient = owner.Client;
            using var forbidden = await ownerClient.GetAsync("/api/v1/favorites");
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

            var otherClient = await NewUserAsync(UserRole.Client);
            using var otherHttpClient = otherClient.Client;
            using var hiddenDelete = await otherHttpClient.DeleteAsync($"/api/v1/favorites/venue/{DemoVenueId}");
            Assert.Equal(HttpStatusCode.NotFound, hiddenDelete.StatusCode);

            using var deleted = await client.DeleteAsync($"/api/v1/favorites/provider/{providerId}");
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        }
    }

    [Fact]
    public async Task NoticesArePagedOwnerScopedAndUseMobileDtoNames()
    {
        var provider = await NewUserAsync(UserRole.Provider);
        using var providerClient = provider.Client;
        var other = await NewUserAsync(UserRole.Client);
        using var otherClient = other.Client;
        var created = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        var ownFirstId = Guid.NewGuid().ToString("D");
        var ownSecondId = Guid.NewGuid().ToString("D");
        var otherId = Guid.NewGuid().ToString("D");
        var notices = factory.Services.GetRequiredService<INoticeRepository>();
        await notices.AddIfAbsentAsync(NewNotice(ownFirstId, provider.UserId, "booking", created));
        await notices.AddIfAbsentAsync(NewNotice(ownSecondId, provider.UserId, "payment", created.AddMinutes(1)));
        await notices.AddIfAbsentAsync(NewNotice(otherId, other.UserId, "message", created.AddMinutes(2)));

        using var first = await providerClient.GetAsync("/api/v1/notices?pageSize=1");
        using var firstJson = JsonDocument.Parse(await first.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Single(firstJson.RootElement.GetProperty("data").EnumerateArray());
        Assert.Equal("payment", firstJson.RootElement.GetProperty("data")[0].GetProperty("type").GetString());
        Assert.True(firstJson.RootElement.GetProperty("data")[0].TryGetProperty("readAt", out _));
        Assert.True(firstJson.RootElement.GetProperty("data")[0].TryGetProperty("createdAt", out _));
        Assert.True(firstJson.RootElement.GetProperty("page").GetProperty("hasMore").GetBoolean());

        using var patch = await providerClient.PatchAsync($"/api/v1/notices/{ownFirstId}/read", content: null);
        using var patchJson = JsonDocument.Parse(await patch.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);
        var readAt = patchJson.RootElement.GetProperty("readAt").GetString();
        Assert.False(string.IsNullOrWhiteSpace(readAt));

        using var repeatedPatch = await providerClient.PatchAsync($"/api/v1/notices/{ownFirstId}/read", content: null);
        using var repeatedJson = JsonDocument.Parse(await repeatedPatch.Content.ReadAsStringAsync());
        Assert.Equal(readAt, repeatedJson.RootElement.GetProperty("readAt").GetString());

        using var hiddenPatch = await providerClient.PatchAsync($"/api/v1/notices/{otherId}/read", content: null);
        Assert.Equal(HttpStatusCode.NotFound, hiddenPatch.StatusCode);

        using var readAll = await providerClient.PostAsync("/api/v1/notices/read-all", content: null);
        using var readAllJson = JsonDocument.Parse(await readAll.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, readAll.StatusCode);
        Assert.Equal(1, readAllJson.RootElement.GetProperty("updatedCount").GetInt32());

        using var repeatedReadAll = await providerClient.PostAsync("/api/v1/notices/read-all", content: null);
        using var repeatedReadAllJson = JsonDocument.Parse(await repeatedReadAll.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, repeatedReadAll.StatusCode);
        Assert.Equal(0, repeatedReadAllJson.RootElement.GetProperty("updatedCount").GetInt32());

        using var own = await providerClient.GetAsync("/api/v1/notices?pageSize=100");
        using var ownJson = JsonDocument.Parse(await own.Content.ReadAsStringAsync());
        Assert.Equal(2, ownJson.RootElement.GetProperty("data").GetArrayLength());
        Assert.All(ownJson.RootElement.GetProperty("data").EnumerateArray(), item =>
            Assert.NotEqual(JsonValueKind.Null, item.GetProperty("readAt").ValueKind));

        using var otherNotices = await otherClient.GetAsync("/api/v1/notices");
        using var otherJson = JsonDocument.Parse(await otherNotices.Content.ReadAsStringAsync());
        Assert.Equal(otherId, otherJson.RootElement.GetProperty("data")[0].GetProperty("id").GetString());
    }

    [Fact]
    public async Task FavoritesAndNoticesRequireAuthenticationAndRejectInvalidPages()
    {
        using var anonymous = factory.CreateClient();
        using var favoritesUnauthorized = await anonymous.GetAsync("/api/v1/favorites");
        using var noticesUnauthorized = await anonymous.GetAsync("/api/v1/notices");
        Assert.Equal(HttpStatusCode.Unauthorized, favoritesUnauthorized.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, noticesUnauthorized.StatusCode);

        var client = await NewUserAsync(UserRole.Client);
        using var clientHttp = client.Client;
        using var invalidFavoritesPage = await clientHttp.GetAsync("/api/v1/favorites?page=501");
        using var invalidNoticesPage = await clientHttp.GetAsync("/api/v1/notices?pageSize=101");
        Assert.Equal(HttpStatusCode.BadRequest, invalidFavoritesPage.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidNoticesPage.StatusCode);
    }

    [Fact]
    public async Task FavoriteRequestRejectsOversizedUntrustedSnapshotFields()
    {
        var user = await NewUserAsync(UserRole.Client);
        using var client = user.Client;
        using var validBoundaries = await client.PostAsJsonAsync("/api/v1/favorites", new
        {
            targetType = "venue",
            targetId = DemoVenueId,
            name = new string('x', 100),
            photoUrl = new string('x', 500)
        });
        using var oversizedName = await client.PostAsJsonAsync("/api/v1/favorites", new
        {
            targetType = "venue",
            targetId = DemoVenueId,
            name = new string('x', 1500)
        });
        using var oversizedPhoto = await client.PostAsJsonAsync("/api/v1/favorites", new
        {
            targetType = "venue",
            targetId = DemoVenueId,
            photoUrl = new string('x', 501)
        });
        using var invalidTargetType = await client.PostAsJsonAsync("/api/v1/favorites", new
        {
            targetType = "venue {$ne:null}",
            targetId = DemoVenueId
        });

        Assert.Equal(HttpStatusCode.Created, validBoundaries.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, oversizedName.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, oversizedPhoto.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidTargetType.StatusCode);
    }

    private static Notice NewNotice(string id, string userId, string kind, DateTime createdAt) => new()
    {
        Id = id,
        UserId = userId,
        Kind = kind,
        Title = $"Aviso {kind}",
        Body = "Prueba de aviso",
        Link = $"/{kind}",
        Read = false,
        CreatedAt = createdAt,
        PurgeAt = createdAt.AddDays(90)
    };

    private async Task<(HttpClient Client, string UserId)> NewUserAsync(UserRole role)
    {
        var userId = Guid.NewGuid().ToString("D");
        var email = $"favorites-notices-{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@virgo.mx";
        const string password = "Strong-password-123";
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var clock = scope.ServiceProvider.GetRequiredService<IClock>();
            var user = new User
            {
                Id = userId,
                Name = "Usuario de prueba",
                Email = email,
                Phone = "+525500000000",
                PasswordHash = string.Empty,
                Role = role,
                CreatedAt = clock.UtcNow,
                UpdatedAt = clock.UtcNow
            };
            user.PasswordHash = hasher.Hash(user, password);
            await users.AddAsync(user);
        }

        var client = factory.CreateClient();
        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var json = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", json.RootElement.GetProperty("accessToken").GetString());
        return (client, userId);
    }
}
