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

// Proveedores (specs 034–041): catálogo, perfil propio y agenda.
public sealed class ProvidersTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string DemoProviderId = "33333333-3333-4333-8333-333333333333";

    [Fact]
    public async Task CatalogListsPublishedProvidersAndFiltersByCategory()
    {
        using var client = factory.CreateClient();

        using var all = await client.GetAsync("/api/v1/providers");
        using var catering = await client.GetAsync("/api/v1/providers?category=Catering");
        using var music = await client.GetAsync("/api/v1/providers?category=M%C3%BAsica");
        using var allBody = JsonDocument.Parse(await all.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, all.StatusCode);
        var demo = Assert.Single(allBody.RootElement.GetProperty("data").EnumerateArray(), item => item.GetProperty("id").GetString() == DemoProviderId);
        Assert.Equal("Banquetes Demo", demo.GetProperty("businessName").GetString());
        Assert.Equal("per_person", demo.GetProperty("pricing").GetString());
        Assert.Equal(4.8, demo.GetProperty("rating").GetProperty("average").GetDouble());
        Assert.False(demo.TryGetProperty("userId", out _));
        Assert.True(allBody.RootElement.TryGetProperty("page", out _));
        Assert.Contains(DemoProviderId, await IdsAsync(catering), StringComparer.Ordinal);
        Assert.DoesNotContain(DemoProviderId, await IdsAsync(music), StringComparer.Ordinal);
    }

    [Theory]
    [InlineData("/api/v1/providers?category=Payasos", "category")]
    [InlineData("/api/v1/providers?pageSize=0", "pageSize")]
    public async Task CatalogRejectsInvalidFilters(string url, string field)
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(url);
        await AssertFieldErrorsAsync(response, field);
    }

    [Fact]
    public async Task DetailAndReviewsOfPublishedProvider()
    {
        using var client = factory.CreateClient();

        using var detail = await client.GetAsync($"/api/v1/providers/{DemoProviderId}");
        using var reviews = await client.GetAsync($"/api/v1/providers/{DemoProviderId}/reviews");
        using var reviewsBody = JsonDocument.Parse(await reviews.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        Assert.Equal(HttpStatusCode.OK, reviews.StatusCode);
        Assert.Equal(12, reviewsBody.RootElement.GetProperty("count").GetInt32());
        Assert.Equal(JsonValueKind.Array, reviewsBody.RootElement.GetProperty("data").ValueKind);
    }

    [Theory]
    [InlineData("/api/v1/providers/00000000-0000-4000-8000-000000000000")]
    [InlineData("/api/v1/providers/no-es-uuid")]
    [InlineData("/api/v1/providers/00000000-0000-4000-8000-000000000000/reviews")]
    [InlineData("/api/v1/providers/{\"$ne\":null}")]
    public async Task UnknownProvidersAre404(string url)
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/v1/providers/me")]
    [InlineData("POST", "/api/v1/providers")]
    [InlineData("PATCH", "/api/v1/providers/me")]
    [InlineData("GET", "/api/v1/providers/me/gigs")]
    [InlineData("POST", "/api/v1/providers/me/gigs")]
    [InlineData("PATCH", "/api/v1/providers/me/gigs/00000000-0000-4000-8000-000000000000")]
    public async Task ProviderRoutesRequireTokenAndProviderRole(string method, string url)
    {
        using var anonymous = factory.CreateClient();
        using var clientRole = await NewClientAsync(UserRole.Client);

        using var noToken = await anonymous.SendAsync(new HttpRequestMessage(new HttpMethod(method), url) { Content = JsonContent.Create(new { }) });
        using var wrongRole = await clientRole.SendAsync(new HttpRequestMessage(new HttpMethod(method), url) { Content = JsonContent.Create(new { }) });

        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, wrongRole.StatusCode);
    }

    [Fact]
    public async Task ProviderCreatesDraftProfileOnlyOnce()
    {
        using var client = await NewClientAsync(UserRole.Provider);

        using var before = await client.GetAsync("/api/v1/providers/me");
        using var created = await client.PostAsJsonAsync("/api/v1/providers", ValidProfile());
        using var again = await client.PostAsJsonAsync("/api/v1/providers", ValidProfile());
        using var mine = await client.GetAsync("/api/v1/providers/me");
        using var body = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var id = body.RootElement.GetProperty("id").GetString();
        using var publicDetail = await factory.CreateClient().GetAsync($"/api/v1/providers/{id}");

        Assert.Equal(HttpStatusCode.NotFound, before.StatusCode);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("draft", body.RootElement.GetProperty("status").GetString());
        Assert.Equal("Incluye mesas", body.RootElement.GetProperty("packages")[0].GetProperty("includes").GetString());
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(HttpStatusCode.OK, mine.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, publicDetail.StatusCode);
    }

    [Fact]
    public async Task ProviderPublishesWithGalleryAndAppearsInCatalog()
    {
        using var client = await NewClientAsync(UserRole.Provider);
        using var created = await client.PostAsJsonAsync("/api/v1/providers", ValidProfile());
        using var createdBody = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var id = createdBody.RootElement.GetProperty("id").GetString();

        using var patch = await client.PatchAsJsonAsync("/api/v1/providers/me", new
        {
            status = "published",
            gallery = new[] { new { url = "https://example.test/b.jpg", order = 2 }, new { url = "https://example.test/a.jpg", order = 1 } }
        });
        using var patchBody = JsonDocument.Parse(await patch.Content.ReadAsStringAsync());
        using var publicDetail = await factory.CreateClient().GetAsync($"/api/v1/providers/{id}");

        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);
        Assert.Equal("published", patchBody.RootElement.GetProperty("status").GetString());
        Assert.Equal("https://example.test/a.jpg", patchBody.RootElement.GetProperty("coverUrl").GetString());
        Assert.Equal("Sonido Fiesta", patchBody.RootElement.GetProperty("businessName").GetString());
        Assert.Equal(HttpStatusCode.OK, publicDetail.StatusCode);
    }

    [Fact]
    public async Task PatchWithoutProfileIs404()
    {
        using var client = await NewClientAsync(UserRole.Provider);
        using var response = await client.PatchAsJsonAsync("/api/v1/providers/me", new { businessName = "Nuevo" });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CreateRejectsInvalidDataByField()
    {
        using var client = await NewClientAsync(UserRole.Provider);

        using var missing = await client.PostAsJsonAsync("/api/v1/providers", new { });
        using var invalid = await client.PostAsJsonAsync("/api/v1/providers", new
        {
            businessName = new string('a', 1500),
            category = "Payasos",
            description = "corta",
            pricing = "por_hora",
            gallery = new[] { new { url = "http://inseguro.test/a.jpg", order = -1 } },
            packages = new[] { new { name = "", price = -5m, includes = new string('x', 201) } }
        });

        await AssertFieldErrorsAsync(missing, "businessName", "category", "description", "pricing");
        await AssertFieldErrorsAsync(invalid, "businessName", "category", "description", "pricing", "gallery[0].url", "gallery[0].order", "packages[0].name", "packages[0].price", "packages[0].includes");
    }

    [Fact]
    public async Task PatchRejectsInvalidStatus()
    {
        using var client = await NewClientAsync(UserRole.Provider);
        using var created = await client.PostAsJsonAsync("/api/v1/providers", ValidProfile());
        using var response = await client.PatchAsJsonAsync("/api/v1/providers/me", new { status = "archived", description = new string('d', 2001) });
        await AssertFieldErrorsAsync(response, "status", "description");
    }

    [Fact]
    public async Task GigsWithoutProfileListEmptyAndCannotBeCreated()
    {
        using var client = await NewClientAsync(UserRole.Provider);

        using var list = await client.GetAsync("/api/v1/providers/me/gigs");
        using var create = await client.PostAsJsonAsync("/api/v1/providers/me/gigs", ValidGig("18:00", "23:00"));
        using var body = JsonDocument.Parse(await list.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(0, body.RootElement.GetProperty("data").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, create.StatusCode);
    }

    [Fact]
    public async Task ProviderManagesTheirAgendaAndGetsOverlapWarnings()
    {
        using var client = await NewClientAsync(UserRole.Provider);
        using var profile = await client.PostAsJsonAsync("/api/v1/providers", ValidProfile());

        using var first = await client.PostAsJsonAsync("/api/v1/providers/me/gigs", ValidGig("18:00", "23:00"));
        using var firstBody = JsonDocument.Parse(await first.Content.ReadAsStringAsync());
        var firstId = firstBody.RootElement.GetProperty("id").GetString();
        using var overlapping = await client.PostAsJsonAsync("/api/v1/providers/me/gigs", ValidGig("22:00", "02:00"));
        using var overlappingBody = JsonDocument.Parse(await overlapping.Content.ReadAsStringAsync());
        using var patch = await client.PatchAsJsonAsync($"/api/v1/providers/me/gigs/{firstId}", new { place = "Jardín Nuevo", amount = 9000m });
        using var patchBody = JsonDocument.Parse(await patch.Content.ReadAsStringAsync());
        using var list = await client.GetAsync("/api/v1/providers/me/gigs");
        using var listBody = JsonDocument.Parse(await list.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(0, firstBody.RootElement.GetProperty("overlaps").GetArrayLength());
        Assert.Equal(HttpStatusCode.Created, overlapping.StatusCode);
        Assert.Equal(firstId, overlappingBody.RootElement.GetProperty("overlaps")[0].GetString());
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);
        Assert.Equal("Jardín Nuevo", patchBody.RootElement.GetProperty("place").GetString());
        Assert.Equal("Boda Ana", patchBody.RootElement.GetProperty("eventName").GetString());
        Assert.Equal(2, listBody.RootElement.GetProperty("data").GetArrayLength());
    }

    [Fact]
    public async Task GigsOfOtherProvidersAre404()
    {
        using var owner = await NewClientAsync(UserRole.Provider);
        using var other = await NewClientAsync(UserRole.Provider);
        using var ownerProfile = await owner.PostAsJsonAsync("/api/v1/providers", ValidProfile());
        using var otherProfile = await other.PostAsJsonAsync("/api/v1/providers", ValidProfile());
        using var created = await owner.PostAsJsonAsync("/api/v1/providers/me/gigs", ValidGig("10:00", "12:00"));
        using var createdBody = JsonDocument.Parse(await created.Content.ReadAsStringAsync());

        using var foreign = await other.PatchAsJsonAsync($"/api/v1/providers/me/gigs/{createdBody.RootElement.GetProperty("id").GetString()}", new { place = "Otro" });
        using var invalidId = await other.PatchAsJsonAsync("/api/v1/providers/me/gigs/no-es-uuid", new { place = "Otro" });

        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, invalidId.StatusCode);
    }

    [Fact]
    public async Task ProviderCanDeleteManualGigButNotOneFromAQuote()
    {
        using var client = await NewClientAsync(UserRole.Provider);
        using var other = await NewClientAsync(UserRole.Provider);
        using var anonymous = factory.CreateClient();
        using var profile = await client.PostAsJsonAsync("/api/v1/providers", ValidProfile());
        using var otherProfile = await other.PostAsJsonAsync("/api/v1/providers", ValidProfile());
        using var manual = await client.PostAsJsonAsync("/api/v1/providers/me/gigs", ValidGig("10:00", "12:00"));
        var manualId = JsonDocument.Parse(await manual.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetString();
        using var fromQuote = await client.PostAsJsonAsync("/api/v1/providers/me/gigs", new
        {
            eventName = "Boda Ana",
            clientName = "Ana",
            place = "Jardín Real",
            date = "2027-06-13",
            start = "18:00",
            end = "23:00",
            amount = 8000m,
            quoteId = Guid.NewGuid().ToString("D")
        });
        var quoteGigId = JsonDocument.Parse(await fromQuote.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetString();

        using var noToken = await anonymous.DeleteAsync($"/api/v1/providers/me/gigs/{manualId}");
        using var foreign = await other.DeleteAsync($"/api/v1/providers/me/gigs/{manualId}");
        using var invalidId = await client.DeleteAsync("/api/v1/providers/me/gigs/no-es-uuid");
        using var blocked = await client.DeleteAsync($"/api/v1/providers/me/gigs/{quoteGigId}");
        using var deleted = await client.DeleteAsync($"/api/v1/providers/me/gigs/{manualId}");
        using var again = await client.DeleteAsync($"/api/v1/providers/me/gigs/{manualId}");
        using var list = await client.GetAsync("/api/v1/providers/me/gigs");

        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, invalidId.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal("application/problem+json", blocked.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Equal([quoteGigId], await IdsAsync(list));
    }

    [Fact]
    public async Task GigRejectsInvalidDataByField()
    {
        using var client = await NewClientAsync(UserRole.Provider);
        using var profile = await client.PostAsJsonAsync("/api/v1/providers", ValidProfile());

        using var response = await client.PostAsJsonAsync("/api/v1/providers/me/gigs", new
        {
            eventName = new string('e', 1500),
            clientName = "",
            place = "Salón",
            date = "2027-13-40",
            start = "25:00",
            end = "8pm",
            amount = -1m,
            quoteId = "no-uuid"
        });

        await AssertFieldErrorsAsync(response, "eventName", "clientName", "date", "start", "end", "amount", "quoteId");
    }

    [Theory]
    [InlineData("minPrice=400&maxPrice=500", true)]
    [InlineData("minPrice=500", false)]
    [InlineData("maxPrice=400", false)]
    [InlineData("rating=4.5", true)]
    [InlineData("rating=4.9", false)]
    [InlineData("q=banquetes", true)]
    [InlineData("q=QUER%C3%89TARO", true)]
    [InlineData("q=.*", false)]
    [InlineData("q=fotograf%C3%ADa", false)]
    public async Task CatalogFiltersByPriceRatingAndText(string query, bool includesDemo)
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"/api/v1/providers?{query}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(includesDemo, (await IdsAsync(response)).Contains(DemoProviderId, StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("minPrice=-1", "minPrice")]
    [InlineData("minPrice=500&maxPrice=100", "maxPrice")]
    [InlineData("rating=6", "rating")]
    public async Task CatalogRejectsInvalidPriceAndRatingFilters(string query, string field)
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync($"/api/v1/providers?{query}");
        await AssertFieldErrorsAsync(response, field);
    }

    [Fact]
    public async Task CatalogRejectsTooLongText()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync($"/api/v1/providers?q={new string('a', 101)}");
        await AssertFieldErrorsAsync(response, "q");
    }

    [Fact]
    public async Task CreatingTheProfileLinksTheUser()
    {
        var (client, userId) = await NewClientWithIdAsync(UserRole.Provider);
        using (client)
        {
            using var created = await client.PostAsJsonAsync("/api/v1/providers", ValidProfile());
            using var body = JsonDocument.Parse(await created.Content.ReadAsStringAsync());

            using var scope = factory.Services.CreateScope();
            var user = await scope.ServiceProvider.GetRequiredService<IUserRepository>().FindByIdAsync(userId);
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            Assert.Equal(body.RootElement.GetProperty("id").GetString(), user!.ProviderId);
        }
    }

    [Fact]
    public async Task NightGigOverlapsWithNextMorning()
    {
        using var client = await NewClientAsync(UserRole.Provider);
        using var profile = await client.PostAsJsonAsync("/api/v1/providers", ValidProfile());

        using var night = await client.PostAsJsonAsync("/api/v1/providers/me/gigs", ValidGig("22:00", "03:00"));
        using var nightBody = JsonDocument.Parse(await night.Content.ReadAsStringAsync());
        using var morning = await client.PostAsJsonAsync("/api/v1/providers/me/gigs", new
        {
            eventName = "Desayuno", clientName = "Luis", place = "Jardín Real", date = "2027-06-13", start = "01:00", end = "04:00", amount = 3000m
        });
        using var morningBody = JsonDocument.Parse(await morning.Content.ReadAsStringAsync());
        using var later = await client.PostAsJsonAsync("/api/v1/providers/me/gigs", new
        {
            eventName = "Comida", clientName = "Eva", place = "Jardín Real", date = "2027-06-13", start = "12:00", end = "15:00", amount = 3000m
        });
        using var laterBody = JsonDocument.Parse(await later.Content.ReadAsStringAsync());

        Assert.Equal(nightBody.RootElement.GetProperty("id").GetString(), morningBody.RootElement.GetProperty("overlaps")[0].GetString());
        Assert.Equal(0, laterBody.RootElement.GetProperty("overlaps").GetArrayLength());
    }

    private static object ValidProfile() => new
    {
        businessName = "Sonido Fiesta",
        category = "Música",
        description = "DJ y sonido profesional para bodas y XV años.",
        pricing = "per_event",
        responseTime = "1 h",
        zones = new[] { "Centro" },
        packages = new[] { new { name = "Básico", price = 8000m, includes = "Incluye mesas" } }
    };

    private static object ValidGig(string start, string end) => new
    {
        eventName = "Boda Ana",
        clientName = "Ana",
        place = "Jardín Real",
        date = "2027-06-12",
        start,
        end,
        amount = 8000m
    };

    private static async Task<string?[]> IdsAsync(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("data").EnumerateArray().Select(item => item.GetProperty("id").GetString()).ToArray();
    }

    private static async Task AssertFieldErrorsAsync(HttpResponseMessage response, params string[] fields)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = body.RootElement.GetProperty("errors");
        foreach (var field in fields)
        {
            Assert.True(errors.TryGetProperty(field, out _), field);
        }
    }

    private async Task<HttpClient> NewClientAsync(UserRole role) => (await NewClientWithIdAsync(role)).Client;

    private async Task<(HttpClient Client, string UserId)> NewClientWithIdAsync(UserRole role)
    {
        string userId;
        var email = $"providers-{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@virgo.mx";
        using (var scope = factory.Services.CreateScope())
        {
            var clock = scope.ServiceProvider.GetRequiredService<IClock>();
            var user = new User
            {
                Id = Guid.NewGuid().ToString("D"), Name = role.ToString(), Email = email, Phone = "+525500000000",
                PasswordHash = string.Empty, Role = role, CreatedAt = clock.UtcNow, UpdatedAt = clock.UtcNow
            };
            user.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Hash(user, "Strong-password-123");
            await scope.ServiceProvider.GetRequiredService<IUserRepository>().AddAsync(user);
            userId = user.Id;
        }

        var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "Strong-password-123" });
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", json.RootElement.GetProperty("accessToken").GetString());
        return (client, userId);
    }
}
