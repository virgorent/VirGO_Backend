using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Application.Moderation;
using VirGo.Domain.Auth;
using Xunit;

namespace VirGo.IntegrationTests;

/// <summary>Spec 104: cada campo de texto libre rechaza lenguaje ofensivo y no guarda nada.</summary>
public sealed class ModerationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Offensive = "Fiesta de pendejos";
    private const string OffensiveLong = "Un salón precioso pero lleno de mierda por todos lados";

    [Fact]
    public async Task OffensiveEventNameIsRejected()
    {
        using var client = await UserAsync(UserRole.Client);

        using var response = await client.PostAsJsonAsync("/api/v1/events", EventBody(Offensive));

        await AssertFieldRejectedAsync(response, "name");
        using var list = await client.GetAsync("/api/v1/events");
        using var json = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        Assert.Empty(json.RootElement.GetProperty("data").EnumerateArray());
    }

    [Fact]
    public async Task RegisterRejectsAnOffensiveName()
    {
        using var anonymous = factory.CreateClient();

        using var response = await anonymous.PostAsJsonAsync("/api/v1/auth/register", new
        {
            name = "Juan Pendejo",
            email = $"mod-{Guid.NewGuid():N}@virgo.mx",
            password = "Strong-password-123",
            phone = "+525500000000"
        });

        await AssertFieldRejectedAsync(response, "name");
    }

    [Theory]
    [InlineData("name", Offensive)]
    [InlineData("shortName", "Pendejos")]
    [InlineData("description", OffensiveLong)]
    [InlineData("address", "Calle de la Chingada 5")]
    [InlineData("services[0].name", "Meseros pendejos")]
    public async Task VenueCreationRejectsEachOffensiveField(string field, string value)
    {
        using var owner = await UserAsync(UserRole.Owner);
        var body = VenueBody();
        if (field == "services[0].name")
        {
            body["services"]![0]!["name"] = value;
        }
        else
        {
            body[field] = value;
        }

        using var response = await owner.PostAsJsonAsync("/api/v1/venues", body);

        await AssertFieldRejectedAsync(response, field);
        using var mine = await owner.GetAsync("/api/v1/venues/mine");
        using var json = JsonDocument.Parse(await mine.Content.ReadAsStringAsync());
        Assert.Empty(json.RootElement.GetProperty("data").EnumerateArray());
    }

    [Fact]
    public async Task VenueEditRejectsAnOffensiveDescriptionAndKeepsTheVenue()
    {
        using var owner = await UserAsync(UserRole.Owner);
        var venueId = await CreateVenueAsync(owner, publish: false);

        using var response = await owner.PatchAsJsonAsync($"/api/v1/venues/{venueId}", new { description = OffensiveLong });

        await AssertFieldRejectedAsync(response, "description");
        using var mine = await owner.GetAsync("/api/v1/venues/mine");
        Assert.DoesNotContain("mierda", await mine.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task BlockNoteIsModerated()
    {
        using var owner = await UserAsync(UserRole.Owner);
        var venueId = await CreateVenueAsync(owner, publish: true);

        using var response = await owner.PostAsJsonAsync($"/api/v1/venues/{venueId}/blocks", new { date = "2027-10-03", reason = "other", note = "Cerrado por pendejos" });

        await AssertFieldRejectedAsync(response, "note");
    }

    [Theory]
    [InlineData("name")]
    [InlineData("table")]
    public async Task GuestFieldsAreModerated(string field)
    {
        using var client = await UserAsync(UserRole.Client);
        var eventId = await CreateEventAsync(client);
        var guest = new Dictionary<string, object?>
        {
            ["name"] = "Ana López", ["phone"] = "+524420000001", ["companions"] = 1, ["status"] = "pending", ["table"] = "Mesa 1"
        };
        guest[field] = field == "table" ? "Mesa putos" : Offensive;

        using var response = await client.PostAsJsonAsync($"/api/v1/events/{eventId}/guests", guest);

        await AssertFieldRejectedAsync(response, field);
        using var guests = await client.GetAsync($"/api/v1/events/{eventId}/guests");
        using var json = JsonDocument.Parse(await guests.Content.ReadAsStringAsync());
        Assert.Empty(json.RootElement.GetProperty("data").EnumerateArray());
    }

    [Fact]
    public async Task TaskTitleIsModerated()
    {
        using var client = await UserAsync(UserRole.Client);
        var eventId = await CreateEventAsync(client);

        using var response = await client.PostAsJsonAsync($"/api/v1/events/{eventId}/tasks", new { title = "Pagarle al cabrón del DJ", dueDate = "2027-02-01", done = false });

        await AssertFieldRejectedAsync(response, "title");
    }

    [Theory]
    [InlineData("message")]
    [InlineData("requestedServices")]
    public async Task QuoteRequestFieldsAreModerated(string field)
    {
        using var owner = await UserAsync(UserRole.Owner);
        var venueId = await CreateVenueAsync(owner, publish: true);
        using var client = await UserAsync(UserRole.Client);
        var body = new Dictionary<string, object?>
        {
            ["target"] = new { type = "venue", id = venueId },
            ["eventType"] = "Boda",
            ["eventDate"] = DateTime.UtcNow.AddDays(90).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            ["guests"] = 100,
            ["message"] = "Hola, quisiera informes.",
            ["requestedServices"] = new[] { "Banquete" }
        };
        body[field] = field == "message" ? "Contesten, pendejos" : new[] { "Banquete", "DJ de mierda" };

        using var response = await client.PostAsJsonAsync("/api/v1/quotes", body);

        await AssertFieldRejectedAsync(response, field);
    }

    [Fact]
    public async Task QuoteAnswerMessageIsModeratedAndTheQuoteStaysUnanswered()
    {
        using var owner = await UserAsync(UserRole.Owner);
        var venueId = await CreateVenueAsync(owner, publish: true);
        using var client = await UserAsync(UserRole.Client);
        using var quote = await client.PostAsJsonAsync("/api/v1/quotes", new
        {
            target = new { type = "venue", id = venueId },
            eventType = "Boda",
            eventDate = DateTime.UtcNow.AddDays(90).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            guests = 100
        });
        Assert.Equal(HttpStatusCode.Created, quote.StatusCode);
        using var created = JsonDocument.Parse(await quote.Content.ReadAsStringAsync());
        var quoteId = created.RootElement.GetProperty("id").GetString()!;

        using var response = await owner.PostAsJsonAsync($"/api/v1/quotes/{quoteId}/response", new { total = 18000m, message = "Ni lo sueñes, cabrón" });

        await AssertFieldRejectedAsync(response, "message");
        using var detail = await client.GetAsync($"/api/v1/quotes/{quoteId}");
        using var json = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        Assert.Equal("sent", json.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task CleanTextStillWorks()
    {
        using var client = await UserAsync(UserRole.Client);

        using var response = await client.PostAsJsonAsync("/api/v1/events", EventBody("XV años de Sofía en el Jardín El Vergel"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private static async Task AssertFieldRejectedAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(body);
        var errors = json.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty(field, out var messages), $"Falta errors.{field} en {body}");
        Assert.Equal(TextModeration.ErrorMessage, messages[0].GetString());
    }

    private static object EventBody(string name) => new { name, eventType = "Boda", date = "2027-08-21", guests = 120, budget = 85000m, hours = 8 };

    private static JsonObject VenueBody() => JsonNode.Parse("""
        {
          "name": "Salón Moderado",
          "shortName": "Moderado",
          "description": "Un salón amplio con jardín y terraza para eventos.",
          "address": "Centro, Querétaro",
          "zone": "Centro",
          "capacity": 200,
          "price": { "base": 1200, "unit": "hour", "minHours": 2 },
          "services": [ { "name": "Meseros", "included": true, "price": 0 } ],
          "categories": [ "Salon" ],
          "amenities": []
        }
        """)!.AsObject();

    private static async Task<string> CreateVenueAsync(HttpClient owner, bool publish)
    {
        using var create = await owner.PostAsJsonAsync("/api/v1/venues", VenueBody());
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var created = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var venueId = created.RootElement.GetProperty("id").GetString()!;
        if (publish)
        {
            using var published = await owner.PostAsync($"/api/v1/venues/{venueId}/publish", null);
            Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        }

        return venueId;
    }

    private static async Task<string> CreateEventAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/events", EventBody("Boda de Ana y Luis"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("id").GetString()!;
    }

    private async Task<HttpClient> UserAsync(UserRole role)
    {
        var email = $"mod-{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@virgo.mx";
        using (var scope = factory.Services.CreateScope())
        {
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
        }

        var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "Strong-password-123" });
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", json.RootElement.GetProperty("accessToken").GetString());
        return client;
    }
}
