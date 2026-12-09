using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Domain.Auth;
using Xunit;

namespace VirGo.IntegrationTests;

public sealed class QuoteResponseTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly string[] RequestedServices = ["Banquete"];
    private static readonly string[] VenueCategories = ["Salon"];
    private static readonly string[] ProviderZones = ["Centro"];

    [Fact]
    public async Task VenueOwnerCanAnswerAQuoteForTheirVenue()
    {
        using var ownerClient = factory.CreateClient();
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await CreateUserTokenAsync(UserRole.Owner));
        var venueId = await CreatePublishedVenueAsync(ownerClient, "Salon Cotizable");
        var quoteId = await CreateClientQuoteAsync(venueId);

        using var response = await ownerClient.PostAsJsonAsync($"/api/v1/quotes/{quoteId}/response", new { total = 18000m, deposit = 5000m, message = "Incluye banquete." });
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("answered", body.RootElement.GetProperty("status").GetString());
    }

    [Theory]
    [InlineData(18000, 20000, null)]
    [InlineData(18000, -1, null)]
    [InlineData(18000, null, 1001)]
    public async Task AnswerOutsideTheStoredLimitsIsRejected(int total, int? deposit, int? messageLength)
    {
        using var ownerClient = factory.CreateClient();
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await CreateUserTokenAsync(UserRole.Owner));
        var venueId = await CreatePublishedVenueAsync(ownerClient, "Salon Limites");
        var quoteId = await CreateClientQuoteAsync(venueId);

        using var response = await ownerClient.PostAsJsonAsync($"/api/v1/quotes/{quoteId}/response", new
        {
            total = (decimal)total,
            deposit = (decimal?)deposit,
            message = messageLength is null ? null : new string('a', messageLength.Value)
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AnswerAtTheNoteLimitIsAccepted()
    {
        using var ownerClient = factory.CreateClient();
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await CreateUserTokenAsync(UserRole.Owner));
        var venueId = await CreatePublishedVenueAsync(ownerClient, "Salon Nota Larga");
        var quoteId = await CreateClientQuoteAsync(venueId);

        using var response = await ownerClient.PostAsJsonAsync($"/api/v1/quotes/{quoteId}/response",
            new { total = 18000m, deposit = 18000m, message = new string('a', 1000) });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task OwnerCannotAnswerAQuoteForAnotherOwnersVenue()
    {
        using var ownerClient = factory.CreateClient();
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await CreateUserTokenAsync(UserRole.Owner));
        var venueId = await CreatePublishedVenueAsync(ownerClient, "Salon Ajeno");
        var quoteId = await CreateClientQuoteAsync(venueId);
        using var otherOwner = factory.CreateClient();
        otherOwner.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await CreateUserTokenAsync(UserRole.Owner));

        using var response = await otherOwner.PostAsJsonAsync($"/api/v1/quotes/{quoteId}/response", new { total = 18000m });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ProviderCannotAnswerAVenueQuote()
    {
        using var ownerClient = factory.CreateClient();
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await CreateUserTokenAsync(UserRole.Owner));
        var venueId = await CreatePublishedVenueAsync(ownerClient, "Salon Solo Dueno");
        var quoteId = await CreateClientQuoteAsync(venueId);
        using var providerClient = factory.CreateClient();
        providerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await CreateUserTokenAsync(UserRole.Provider));
        await CreatePublishedProviderAsync(providerClient, "Proveedor Sin Salon");

        using var response = await providerClient.PostAsJsonAsync($"/api/v1/quotes/{quoteId}/response", new { total = 18000m });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ProviderCannotSeeOrAnswerAnotherProvidersQuote()
    {
        using var providerA = factory.CreateClient();
        providerA.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await CreateUserTokenAsync(UserRole.Provider));
        var providerAId = await CreatePublishedProviderAsync(providerA, "Proveedor A");
        using var providerB = factory.CreateClient();
        providerB.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await CreateUserTokenAsync(UserRole.Provider));
        await CreatePublishedProviderAsync(providerB, "Proveedor B");
        var quoteId = await CreateClientQuoteAsync(providerAId, "provider");

        using var listB = await providerB.GetAsync("/api/v1/quotes");
        using var listBJson = JsonDocument.Parse(await listB.Content.ReadAsStringAsync());
        using var detailB = await providerB.GetAsync($"/api/v1/quotes/{quoteId}");
        using var answerB = await providerB.PostAsJsonAsync($"/api/v1/quotes/{quoteId}/response", new { total = 18000m });
        using var detailA = await providerA.GetAsync($"/api/v1/quotes/{quoteId}");

        Assert.Equal(HttpStatusCode.OK, listB.StatusCode);
        Assert.DoesNotContain(listBJson.RootElement.GetProperty("data").EnumerateArray(), item => item.GetProperty("id").GetString() == quoteId);
        Assert.Equal(HttpStatusCode.NotFound, detailB.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, answerB.StatusCode);
        Assert.Equal(HttpStatusCode.OK, detailA.StatusCode);
    }

    [Fact]
    public async Task OwnerCannotAnswerAProviderQuote()
    {
        using var providerClient = factory.CreateClient();
        providerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await CreateUserTokenAsync(UserRole.Provider));
        var providerId = await CreatePublishedProviderAsync(providerClient, "Proveedor Solo Suyo");
        var quoteId = await CreateClientQuoteAsync(providerId, "provider");
        using var ownerClient = factory.CreateClient();
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await CreateUserTokenAsync(UserRole.Owner));

        using var response = await ownerClient.PostAsJsonAsync($"/api/v1/quotes/{quoteId}/response", new { total = 18000m });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("event")]
    public async Task QuoteWithoutAValidTargetTypeIsRejected(string? type)
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await CreateUserTokenAsync(UserRole.Client));

        using var response = await client.PostAsJsonAsync("/api/v1/quotes", new
        {
            target = new { type, id = Guid.NewGuid().ToString("D") },
            eventType = "Boda",
            eventDate = "2027-05-15",
            guests = 100,
            requestedServices = RequestedServices
        });
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty("target.type", out _));
    }

    [Fact]
    public async Task QuoteValidationReturnsFieldErrors()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LoginAsync(client));

        using var response = await client.PostAsJsonAsync("/api/v1/quotes", new
        {
            target = new { type = "venue", id = "11111111-1111-4111-8111-111111111111" },
            eventType = "Boda",
            eventDate = "2020-01-01",
            guests = 0,
            requestedServices = RequestedServices
        });
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = body.RootElement.GetProperty("errors");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(errors.TryGetProperty("eventDate", out _));
        Assert.True(errors.TryGetProperty("guests", out _));
        Assert.False(errors.TryGetProperty("eventType", out _));
    }

    [Fact]
    public async Task QuoteResponsesDoNotExposeTheClientId()
    {
        using var ownerClient = factory.CreateClient();
        ownerClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await CreateUserTokenAsync(UserRole.Owner));
        var venueId = await CreatePublishedVenueAsync(ownerClient, "Salon Privado");
        var quoteId = await CreateClientQuoteAsync(venueId);

        using var answered = await ownerClient.PostAsJsonAsync($"/api/v1/quotes/{quoteId}/response", new { total = 18000m });
        using var detail = await ownerClient.GetAsync($"/api/v1/quotes/{quoteId}");
        using var list = await ownerClient.GetAsync("/api/v1/quotes");

        foreach (var response in new[] { answered, detail })
        {
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.False(json.RootElement.TryGetProperty("clientId", out _));
            Assert.True(json.RootElement.TryGetProperty("clientName", out _));
        }
        using var listJson = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        Assert.All(listJson.RootElement.GetProperty("data").EnumerateArray(), item => Assert.False(item.TryGetProperty("clientId", out _)));
    }

    private static async Task<string> CreatePublishedVenueAsync(HttpClient ownerClient, string name)
    {
        using var create = await ownerClient.PostAsJsonAsync("/api/v1/venues", new
        {
            name,
            shortName = name,
            description = "Un salon creado para probar cotizaciones.",
            address = "Centro, Querétaro",
            zone = "Centro",
            capacity = 200,
            price = new { @base = 1200m, unit = "hour", minHours = 2 },
            services = Array.Empty<object>(),
            categories = VenueCategories,
            amenities = Array.Empty<string>()
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var created = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var venueId = created.RootElement.GetProperty("id").GetString()!;
        using var publish = await ownerClient.PostAsync($"/api/v1/venues/{venueId}/publish", null);
        Assert.Equal(HttpStatusCode.OK, publish.StatusCode);
        return venueId;
    }

    private static async Task<string> CreatePublishedProviderAsync(HttpClient providerClient, string businessName)
    {
        using var create = await providerClient.PostAsJsonAsync("/api/v1/providers", new
        {
            businessName,
            category = "Música",
            description = "Música profesional para bodas y eventos sociales.",
            pricing = "per_event",
            responseTime = "1 h",
            zones = ProviderZones,
            packages = new[] { new { name = "Básico", price = 8000m, includes = "DJ y sonido" } }
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var created = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        using var publish = await providerClient.PatchAsJsonAsync("/api/v1/providers/me", new { status = "published" });
        Assert.Equal(HttpStatusCode.OK, publish.StatusCode);
        return created.RootElement.GetProperty("id").GetString()!;
    }

    private async Task<string> CreateClientQuoteAsync(string targetId, string targetType = "venue")
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await CreateUserTokenAsync(UserRole.Client));
        using var response = await client.PostAsJsonAsync("/api/v1/quotes", new
        {
            target = new { type = targetType, id = targetId },
            eventType = "Boda",
            eventDate = "2027-05-15",
            guests = 150,
            requestedServices = RequestedServices
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("id").GetString()!;
    }

    private static async Task<string> LoginAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = "demo@virgo.mx", password = "VirGo-local-only-password" });
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("accessToken").GetString()!;
    }

    private async Task<string> CreateUserTokenAsync(UserRole role)
    {
        var email = $"{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@virgo.mx";
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var user = new User
        {
            Id = Guid.NewGuid().ToString("D"),
            Name = role.ToString(),
            Email = email,
            Phone = "+525500000000",
            PasswordHash = string.Empty,
            Role = role,
            CreatedAt = clock.UtcNow,
            UpdatedAt = clock.UtcNow
        };
        user.PasswordHash = passwordHasher.Hash(user, "Strong-password-123");
        await users.AddAsync(user);
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = "Strong-password-123"
        });
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("accessToken").GetString()!;
    }
}
