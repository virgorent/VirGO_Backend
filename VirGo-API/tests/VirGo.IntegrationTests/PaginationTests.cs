using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Application.Marketplace;
using VirGo.Domain.Auth;
using Xunit;

namespace VirGo.IntegrationTests;

/// <summary>Spec 103: paginación de salones, cotizaciones, reservas y eventos.</summary>
public sealed class PaginationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string PublishedVenueId = "11111111-1111-4111-8111-111111111111";

    [Fact]
    public async Task CatalogPagesAndReportsHasMore()
    {
        const string zone = "Antea";
        var created = new List<string>();
        for (var i = 0; i < 3; i++)
        {
            created.Add(await PublishVenueAsync(zone, $"Salón Antea {i}"));
        }

        using var client = factory.CreateClient();
        var first = await GetPageAsync(client, $"/api/v1/venues?zone={zone}&pageSize=2");
        var second = await GetPageAsync(client, $"/api/v1/venues?zone={zone}&pageSize=2&page=2");

        Assert.Equal(2, first.Ids.Count);
        Assert.True(first.HasMore);
        Assert.Single(second.Ids);
        Assert.False(second.HasMore);
        Assert.Equal(created.Order(StringComparer.Ordinal), first.Ids.Concat(second.Ids));
    }

    [Theory]
    [InlineData("/api/v1/venues", false)]
    [InlineData("/api/v1/quotes", true)]
    [InlineData("/api/v1/bookings", true)]
    [InlineData("/api/v1/events", true)]
    public async Task ListsWithoutParametersKeepTodaysShape(string path, bool needsClient)
    {
        using var client = needsClient ? await NewUserAsync(UserRole.Client) : factory.CreateClient();

        using var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(JsonValueKind.Array, json.RootElement.GetProperty("data").ValueKind);
        var page = json.RootElement.GetProperty("page");
        Assert.Equal(1, page.GetProperty("number").GetInt32());
        Assert.Equal(100, page.GetProperty("size").GetInt32());
    }

    [Theory]
    [InlineData("page=0", "page")]
    [InlineData("page=501", "page")]
    [InlineData("pageSize=0", "pageSize")]
    [InlineData("pageSize=101", "pageSize")]
    public async Task OutOfRangeParametersAreFieldErrors(string query, string field)
    {
        using var client = await NewUserAsync(UserRole.Client);
        foreach (var path in new[] { "/api/v1/venues", "/api/v1/quotes", "/api/v1/bookings", "/api/v1/events" })
        {
            using var response = await client.GetAsync($"{path}?{query}");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.True(json.RootElement.GetProperty("errors").TryGetProperty(field, out _), $"{path}?{query}");
        }
    }

    [Fact]
    public async Task NonNumericPageIsRejected()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/venues?page=dos");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task EventsPagesNeverRepeatOrSkip()
    {
        using var client = await NewUserAsync(UserRole.Client);
        var created = new List<string>();
        foreach (var date in new[] { "2027-03-01", "2027-01-15", "2027-03-01" })
        {
            using var response = await client.PostAsJsonAsync("/api/v1/events", new
            {
                name = $"Evento {date}", eventType = "Boda", date, guests = 80, budget = 50000m, hours = 6
            });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            created.Add(json.RootElement.GetProperty("id").GetString()!);
        }

        var seen = new List<string>();
        for (var page = 1; page <= 2; page++)
        {
            var result = await GetPageAsync(client, $"/api/v1/events?pageSize=2&page={page}");
            seen.AddRange(result.Ids);
            Assert.Equal(page == 1, result.HasMore);
        }

        Assert.Equal(3, seen.Count);
        Assert.Equal(created.Order(StringComparer.Ordinal), seen.Order(StringComparer.Ordinal));
        Assert.Equal(created[1], seen[0]);
    }

    [Fact]
    public async Task QuotesAndBookingsPageNewestFirst()
    {
        using var client = await NewUserAsync(UserRole.Client);
        var quoteIds = new List<string>();
        foreach (var date in new[] { "2027-05-10", "2027-05-11" })
        {
            using var response = await client.PostAsJsonAsync("/api/v1/quotes", new
            {
                target = new { type = "venue", id = PublishedVenueId },
                eventType = "Boda",
                eventDate = date,
                guests = 100
            });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            quoteIds.Add(json.RootElement.GetProperty("id").GetString()!);
        }

        var first = await GetPageAsync(client, "/api/v1/quotes?pageSize=1");
        var second = await GetPageAsync(client, "/api/v1/quotes?pageSize=1&page=2");
        Assert.Single(first.Ids);
        Assert.True(first.HasMore);
        Assert.Single(second.Ids);
        Assert.False(second.HasMore);
        Assert.Equal(quoteIds.Order(StringComparer.Ordinal), first.Ids.Concat(second.Ids).Order(StringComparer.Ordinal));

        var bookings = await GetPageAsync(client, "/api/v1/bookings?pageSize=1");
        Assert.Empty(bookings.Ids);
        Assert.False(bookings.HasMore);
    }

    private static async Task<(List<string> Ids, bool HasMore)> GetPageAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var ids = json.RootElement.GetProperty("data").EnumerateArray().Select(item => item.GetProperty("id").GetString()!).ToList();
        return (ids, json.RootElement.GetProperty("page").GetProperty("hasMore").GetBoolean());
    }

    private async Task<string> PublishVenueAsync(string zone, string name)
    {
        using var scope = factory.Services.CreateScope();
        var venues = scope.ServiceProvider.GetRequiredService<IVenueRepository>();
        const string ownerId = "33333333-3333-4333-8333-333333333333";
        var venue = await venues.CreateAsync(new CreateVenueCommand(
            ownerId, name, name, "Salón de prueba", "Av. Antea 1", zone, null, 150, 30000m, "day", 4,
            [], [new VenuePhotoCommand("https://example.com/foto.jpg", 0)], ["Salon"], []));
        var published = await venues.PublishAsync(venue.Id, ownerId);
        Assert.NotNull(published);
        return venue.Id;
    }

    private async Task<HttpClient> NewUserAsync(UserRole role)
    {
        var email = $"paging-{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@virgo.mx";
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
            var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var clock = scope.ServiceProvider.GetRequiredService<IClock>();
            var user = new User
            {
                Id = Guid.NewGuid().ToString("D"),
                Name = "Cliente Paginado",
                Email = email,
                Phone = "+525500000000",
                PasswordHash = string.Empty,
                Role = role,
                CreatedAt = clock.UtcNow,
                UpdatedAt = clock.UtcNow
            };
            user.PasswordHash = passwordHasher.Hash(user, "Strong-password-123");
            await users.AddAsync(user);
        }

        var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "Strong-password-123" });
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", json.RootElement.GetProperty("accessToken").GetString());
        return client;
    }
}
