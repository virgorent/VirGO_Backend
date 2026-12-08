using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Application.Marketplace;
using VirGo.Domain.Auth;
using VirGo.Domain.Marketplace;
using Xunit;

namespace VirGo.IntegrationTests;

/// <summary>
/// Specs 063 (aceptar), 064 (rechazar) y 065 (vencimiento interno) de cotizaciones.
/// </summary>
public sealed class QuoteDecisionTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string UnknownQuoteId = "99999999-9999-4999-8999-999999999999";
    private static readonly string[] VenueCategories = ["Salon"];

    [Theory]
    [InlineData("accept", "accepted")]
    [InlineData("reject", "rejected")]
    public async Task ClientDecidesAnAnsweredQuote(string action, string status)
    {
        var scenario = await AnsweredQuoteAsync();

        using var response = await DecideAsync(scenario.Client, scenario.QuoteId, action, "decision-key-1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(status, json.RootElement.GetProperty("status").GetString());
        Assert.Equal(18000m, json.RootElement.GetProperty("response").GetProperty("total").GetDecimal());
        Assert.False(json.RootElement.TryGetProperty("clientId", out _));
        Assert.Equal(status, await StatusAsync(scenario.Client, scenario.QuoteId));
    }

    [Theory]
    [InlineData("accept")]
    [InlineData("reject")]
    public async Task AQuoteWithoutAnAnswerCannotBeDecided(string action)
    {
        var scenario = await SentQuoteAsync();

        using var response = await DecideAsync(scenario.Client, scenario.QuoteId, action, "decision-key-1");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("sent", await StatusAsync(scenario.Client, scenario.QuoteId));
    }

    [Theory]
    [InlineData("accept", "reject", "accepted")]
    [InlineData("reject", "accept", "rejected")]
    public async Task ADecisionIsFinal(string first, string second, string finalStatus)
    {
        var scenario = await AnsweredQuoteAsync();
        using var firstResponse = await DecideAsync(scenario.Client, scenario.QuoteId, first, "first-key");
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);

        using var secondResponse = await DecideAsync(scenario.Client, scenario.QuoteId, second, "second-key");

        Assert.Equal(HttpStatusCode.Conflict, secondResponse.StatusCode);
        Assert.Equal(finalStatus, await StatusAsync(scenario.Client, scenario.QuoteId));
    }

    [Theory]
    [InlineData("accept")]
    [InlineData("reject")]
    public async Task AnotherClientGetsNotFoundAndTheQuoteDoesNotChange(string action)
    {
        var scenario = await AnsweredQuoteAsync();
        using var stranger = await ClientAsync(UserRole.Client);

        using var response = await DecideAsync(stranger, scenario.QuoteId, action, "stranger-key");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("answered", await StatusAsync(scenario.Client, scenario.QuoteId));
    }

    [Theory]
    [InlineData("accept")]
    [InlineData("reject")]
    public async Task TheVenueOwnerCannotDecideForTheClient(string action)
    {
        var scenario = await AnsweredQuoteAsync();

        using var response = await scenario.Owner.PostAsync($"/api/v1/quotes/{scenario.QuoteId}/{action}", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("answered", await StatusAsync(scenario.Client, scenario.QuoteId));
    }

    [Theory]
    [InlineData("accept", UnknownQuoteId)]
    [InlineData("reject", UnknownQuoteId)]
    [InlineData("accept", "no-es-un-guid")]
    [InlineData("reject", "' OR 1=1 --")]
    public async Task UnknownOrInvalidQuoteIsNotFound(string action, string quoteId)
    {
        using var client = await ClientAsync(UserRole.Client);

        using var response = await DecideAsync(client, Uri.EscapeDataString(quoteId), action, "unknown-key");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("accept")]
    [InlineData("reject")]
    public async Task DecisionsRequireAToken(string action)
    {
        using var anonymous = factory.CreateClient();

        using var response = await anonymous.PostAsync($"/api/v1/quotes/{UnknownQuoteId}/{action}", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    /// <summary>
    /// Spec 065: vencimiento es interno; no hay endpoint HTTP para expiración.
    /// </summary>
    [Theory]
    [InlineData(UserRole.Client)]
    [InlineData(UserRole.Owner)]
    [InlineData(UserRole.Provider)]
    public async Task NoAppRoleCanExpireAQuote(UserRole role)
    {
        var scenario = await AnsweredQuoteAsync();
        using var caller = role switch
        {
            UserRole.Owner => scenario.Owner,
            _ => await ClientAsync(role)
        };

        using var response = await caller.PostAsync($"/api/v1/quotes/{scenario.QuoteId}/expire", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("answered", await StatusAsync(scenario.Client, scenario.QuoteId));
    }

    /// <summary>
    /// Contrato con Móvil: reservar con la cotización ya la acepta por dentro. Si antes se llamó a /accept,
    /// la reserva con ese <c>quoteId</c> se rechaza (400) y la cotización sigue aceptada.
    /// </summary>
    [Fact]
    public async Task AnAcceptedQuoteCannotBeBookedAgain()
    {
        var scenario = await AnsweredQuoteAsync();
        using var accept = await DecideAsync(scenario.Client, scenario.QuoteId, "accept", "booking-conflict-key");
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/bookings")
        {
            Content = JsonContent.Create(new { quoteId = scenario.QuoteId, venueId = scenario.VenueId, date = scenario.EventDate, hours = 4 })
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        using var booking = await scenario.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, booking.StatusCode);
        Assert.Equal("accepted", await StatusAsync(scenario.Client, scenario.QuoteId));
    }

    [Fact]
    public async Task AcceptanceIsIdempotentForTheSameKeyAndRejectsDifferentKeys()
    {
        var scenario = await AnsweredQuoteAsync();

        using var first = await DecideAsync(scenario.Client, scenario.QuoteId, "accept", "stable-accept-key");
        using var replay = await DecideAsync(scenario.Client, scenario.QuoteId, "accept", "stable-accept-key");
        using var different = await DecideAsync(scenario.Client, scenario.QuoteId, "accept", "other-key");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, different.StatusCode);
        Assert.Equal("accepted", await StatusAsync(scenario.Client, scenario.QuoteId));
    }

    [Fact]
    public async Task AcceptanceRequiresAnIdempotencyKey()
    {
        var scenario = await AnsweredQuoteAsync();

        using var response = await scenario.Client.PostAsync($"/api/v1/quotes/{scenario.QuoteId}/accept", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("answered", await StatusAsync(scenario.Client, scenario.QuoteId));
    }

    [Fact]
    public async Task AcceptanceExpiresAfterFifteenDays()
    {
        var scenario = await AnsweredQuoteAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IQuoteRepository>();
            var clock = scope.ServiceProvider.GetRequiredService<IClock>();
            var quote = await repository.FindByIdAsync(scenario.QuoteId);
            Assert.NotNull(quote);
            var old = CopyQuote(quote!, clock.UtcNow.AddDays(-15));
            Assert.NotNull(await repository.UpdateAsync(old, "answered"));
        }

        using var response = await DecideAsync(scenario.Client, scenario.QuoteId, "accept", "expired-quote-key");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("answered", await StatusAsync(scenario.Client, scenario.QuoteId));
    }

    private async Task<QuoteScenario> AnsweredQuoteAsync()
    {
        var scenario = await SentQuoteAsync();
        using var answer = await scenario.Owner.PostAsJsonAsync(
            $"/api/v1/quotes/{scenario.QuoteId}/response",
            new { total = 18000m, deposit = 5000m, message = "Incluye banquete." });
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        return scenario;
    }

    private async Task<QuoteScenario> SentQuoteAsync()
    {
        var owner = await ClientAsync(UserRole.Owner);
        var venueId = await CreatePublishedVenueAsync(owner);
        var client = await ClientAsync(UserRole.Client);
        var eventDate = DateTime.UtcNow.AddDays(120).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        using var response = await client.PostAsJsonAsync("/api/v1/quotes", new
        {
            target = new { type = "venue", id = venueId },
            eventType = "Boda",
            eventDate,
            guests = 150
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return new QuoteScenario(client, owner, venueId, json.RootElement.GetProperty("id").GetString()!, eventDate);
    }

    private static async Task<string> StatusAsync(HttpClient client, string quoteId)
    {
        using var response = await client.GetAsync($"/api/v1/quotes/{quoteId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("status").GetString()!;
    }

    private static async Task<HttpResponseMessage> DecideAsync(HttpClient client, string quoteId, string action, string key)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/quotes/{quoteId}/{action}");
        if (action == "accept") request.Headers.Add("Idempotency-Key", key);
        return await client.SendAsync(request);
    }

    private static Quote CopyQuote(Quote quote, DateTime createdAt) => new()
    {
        Id = quote.Id,
        ClientId = quote.ClientId,
        ClientName = quote.ClientName,
        TargetType = quote.TargetType,
        TargetId = quote.TargetId,
        TargetName = quote.TargetName,
        EventId = quote.EventId,
        EventType = quote.EventType,
        EventDate = quote.EventDate,
        Guests = quote.Guests,
        RequestedServices = quote.RequestedServices,
        Message = quote.Message,
        Response = quote.Response is null ? null : new QuoteResponse
        {
            Total = quote.Response.Total,
            Deposit = quote.Response.Deposit,
            Message = quote.Response.Message,
            ValidUntil = createdAt.AddDays(15)
        },
        Status = quote.Status,
        AcceptanceIdempotencyKey = quote.AcceptanceIdempotencyKey,
        CreatedAt = createdAt,
        UpdatedAt = quote.UpdatedAt
    };

    private static async Task<string> CreatePublishedVenueAsync(HttpClient owner)
    {
        using var create = await owner.PostAsJsonAsync("/api/v1/venues", new
        {
            name = "Salón Decisiones",
            shortName = "Decisiones",
            description = "Un salón creado para probar decisiones de cotización.",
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
        using var publish = await owner.PostAsync($"/api/v1/venues/{venueId}/publish", null);
        Assert.Equal(HttpStatusCode.OK, publish.StatusCode);
        return venueId;
    }

    private async Task<HttpClient> ClientAsync(UserRole role)
    {
        var email = $"decide-{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@virgo.mx";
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

    private sealed record QuoteScenario(HttpClient Client, HttpClient Owner, string VenueId, string QuoteId, string EventDate);
}
