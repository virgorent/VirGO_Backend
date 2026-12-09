using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Application.Jobs;
using VirGo.Application.Marketplace;
using VirGo.Application.Push;
using VirGo.Domain.Auth;
using VirGo.Infrastructure.Jobs;
using Xunit;

namespace VirGo.IntegrationTests;

// Spec 105: registro de teléfonos y trabajos de push al crear cotizaciones, respuestas y mensajes.
public sealed class PushTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "Strong-password-123";
    private static readonly string[] Services = ["Banquete"];
    private static readonly string[] Categories = ["Bodas"];
    private static readonly string[] ProviderZones = ["Centro"];

    [Fact]
    public async Task RegisteringTheSameTokenIsIdempotent()
    {
        var (client, user) = await NewUserAsync(UserRole.Client);
        var token = NewToken();

        using var first = await client.PostAsJsonAsync("/api/v1/devices", new { token, platform = "android", appVersion = "0.3.1" });
        using var second = await client.PostAsJsonAsync("/api/v1/devices", new { token, platform = "android", appVersion = "0.3.2" });
        using var firstBody = JsonDocument.Parse(await first.Content.ReadAsStringAsync());
        using var secondBody = JsonDocument.Parse(await second.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(firstBody.RootElement.GetProperty("deviceId").GetString(), secondBody.RootElement.GetProperty("deviceId").GetString());
        Assert.Equal("0.3.2", secondBody.RootElement.GetProperty("appVersion").GetString());
        Assert.False(secondBody.RootElement.TryGetProperty("token", out _));
        Assert.Single(await Devices().ListForUserAsync(user.Id));
    }

    [Fact]
    public async Task ATokenUsedByAnotherAccountMovesToTheNewOne()
    {
        var (first, firstUser) = await NewUserAsync(UserRole.Client);
        var (second, secondUser) = await NewUserAsync(UserRole.Owner);
        var token = NewToken();

        using var a = await first.PostAsJsonAsync("/api/v1/devices", new { token, platform = "android" });
        using var b = await second.PostAsJsonAsync("/api/v1/devices", new { token, platform = "android" });

        Assert.Equal(HttpStatusCode.OK, b.StatusCode);
        Assert.Empty(await Devices().ListForUserAsync(firstUser.Id));
        Assert.Single(await Devices().ListForUserAsync(secondUser.Id));
    }

    [Fact]
    public async Task OnlyTenDevicesPerPersonAreKept()
    {
        var (client, user) = await NewUserAsync(UserRole.Client);
        for (var index = 0; index < 11; index++)
        {
            using var response = await client.PostAsJsonAsync("/api/v1/devices", new { token = NewToken(), platform = "android" });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        Assert.Equal(10, (await Devices().ListForUserAsync(user.Id)).Count);
    }

    [Theory]
    [InlineData(513, "android", "0.3.1", "token")]
    [InlineData(0, "android", "0.3.1", "token")]
    [InlineData(20, "ios", "0.3.1", "platform")]
    [InlineData(20, "android", "123456789012345678901", "appVersion")]
    public async Task InvalidRegistrationsAre400(int tokenLength, string platform, string appVersion, string field)
    {
        var (client, _) = await NewUserAsync(UserRole.Client);

        using var response = await client.PostAsJsonAsync("/api/v1/devices", new { token = new string('t', tokenLength), platform, appVersion });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty(field, out _), field);
    }

    [Fact]
    public async Task DevicesRequireASession()
    {
        using var client = factory.CreateClient();
        using var register = await client.PostAsJsonAsync("/api/v1/devices", new { token = NewToken(), platform = "android" });
        using var remove = await client.DeleteAsync($"/api/v1/devices/{Guid.NewGuid():D}");

        Assert.Equal(HttpStatusCode.Unauthorized, register.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, remove.StatusCode);
    }

    [Fact]
    public async Task DeletingSomeoneElsesDeviceIs204ButKeepsIt()
    {
        var (owner, ownerUser) = await NewUserAsync(UserRole.Client);
        var (other, _) = await NewUserAsync(UserRole.Client);
        using var created = await owner.PostAsJsonAsync("/api/v1/devices", new { token = NewToken(), platform = "android" });
        using var body = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var deviceId = body.RootElement.GetProperty("deviceId").GetString();

        using var foreign = await other.DeleteAsync($"/api/v1/devices/{deviceId}");
        Assert.Equal(HttpStatusCode.NoContent, foreign.StatusCode);
        Assert.Single(await Devices().ListForUserAsync(ownerUser.Id));

        using var own = await owner.DeleteAsync($"/api/v1/devices/{deviceId}");
        using var missing = await owner.DeleteAsync($"/api/v1/devices/{deviceId}");
        Assert.Equal(HttpStatusCode.NoContent, own.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, missing.StatusCode);
        Assert.Empty(await Devices().ListForUserAsync(ownerUser.Id));
    }

    [Fact]
    public async Task QuoteCreatedAndAnsweredQueuePushForTheRightPeople()
    {
        var (ownerClient, owner) = await NewUserAsync(UserRole.Owner);
        var venueId = await PublishedVenueAsync(owner.Id);
        var (client, clientUser) = await NewUserAsync(UserRole.Client);

        using var created = await client.PostAsJsonAsync("/api/v1/quotes", new
        {
            target = new { type = "venue", id = venueId },
            eventType = "Boda",
            eventDate = DateTime.UtcNow.AddDays(60).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            guests = 100,
            requestedServices = Services
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var quote = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var quoteId = quote.RootElement.GetProperty("id").GetString()!;

        using var answered = await ownerClient.PostAsJsonAsync($"/api/v1/quotes/{quoteId}/response", new { total = 18000m });
        Assert.Equal(HttpStatusCode.OK, answered.StatusCode);

        Assert.Contains(Jobs(), job => job.Type == JobTypes.QuoteCreated && job.Get("quoteId") == quoteId && job.Get("ownerId") == owner.Id);
        Assert.Contains(Jobs(), job => job.Type == JobTypes.QuoteAnswered && job.Get("quoteId") == quoteId && job.Get("clientId") == clientUser.Id);
    }

    [Fact]
    public async Task ProviderQuoteIsListedAnswerableAndQueuesPushToProfileOwner()
    {
        var (providerClient, providerUser) = await NewUserAsync(UserRole.Provider);
        using var profileResponse = await providerClient.PostAsJsonAsync("/api/v1/providers", new
        {
            businessName = "Proveedor para cotización",
            category = "Música",
            description = "Música profesional para bodas y eventos sociales.",
            pricing = "per_event",
            responseTime = "1 h",
            zones = ProviderZones,
            packages = new[] { new { name = "Básico", price = 8000m, includes = "DJ y sonido" } }
        });
        using var profileJson = JsonDocument.Parse(await profileResponse.Content.ReadAsStringAsync());
        var providerId = profileJson.RootElement.GetProperty("id").GetString();
        using var publish = await providerClient.PatchAsJsonAsync("/api/v1/providers/me", new { status = "published" });
        Assert.Equal(HttpStatusCode.OK, publish.StatusCode);

        var (client, _) = await NewUserAsync(UserRole.Client);
        using var created = await client.PostAsJsonAsync("/api/v1/quotes", new
        {
            target = new { type = "provider", id = providerId },
            eventType = "Boda",
            eventDate = DateTime.UtcNow.AddDays(60).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            guests = 100,
            requestedServices = Services
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var quote = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var quoteId = quote.RootElement.GetProperty("id").GetString()!;

        using var list = await providerClient.GetAsync("/api/v1/quotes");
        using var listedJson = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        Assert.Contains(listedJson.RootElement.GetProperty("data").EnumerateArray(), item => item.GetProperty("id").GetString() == quoteId);
        using var response = await providerClient.PostAsJsonAsync($"/api/v1/quotes/{quoteId}/response", new { total = 18000m });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(Jobs(), job => job.Type == JobTypes.QuoteCreated && job.Get("quoteId") == quoteId && job.Get("ownerId") == providerUser.Id);
    }

    [Fact]
    public async Task NewChatMessageQueuesPushForTheOtherPersonWithoutTheText()
    {
        var (ownerClient, owner) = await NewUserAsync(UserRole.Owner);
        var venueId = await PublishedVenueAsync(owner.Id);
        var (client, _) = await NewUserAsync(UserRole.Client);

        using var start = await client.PostAsJsonAsync("/api/v1/conversations", new { target = new { type = "venue", id = venueId }, text = "Mensaje privado sobre mi boda" });
        using var body = JsonDocument.Parse(await start.Content.ReadAsStringAsync());
        var conversationId = body.RootElement.GetProperty("id").GetString();

        var push = Assert.Single(Jobs(), job => job.Type == JobTypes.PushSend && job.Get("userId") == owner.Id && job.Get("id") == conversationId);
        Assert.Equal("message", push.Get("pushType"));
        Assert.DoesNotContain(push.Data!.Values, value => value.Contains("boda", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("confirmed", JobTypes.BookingConfirmed)]
    [InlineData("cancelled", JobTypes.BookingCancelled)]
    public async Task OwnerStatusChangeQueuesPushForTheClient(string status, string jobType)
    {
        var (ownerClient, owner) = await NewUserAsync(UserRole.Owner);
        var venueId = await PublishedVenueAsync(owner.Id);
        var clientId = Guid.NewGuid().ToString("D");
        var bookingId = Guid.NewGuid().ToString("D");
        using (var scope = factory.Services.CreateScope())
        {
            var now = DateTime.UtcNow;
            await scope.ServiceProvider.GetRequiredService<IBookingRepository>().AddAsync(new VirGo.Domain.Marketplace.Booking
            {
                Id = bookingId, ClientId = clientId, IdempotencyKey = Guid.NewGuid().ToString("N"), ClientName = "Ana", VenueId = venueId,
                VenueName = "Salón Push", Date = now.AddDays(40).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                Hours = 5, Total = 30000m, Deposit = 5000m, Folio = $"VG-{Guid.NewGuid():N}"[..12], Status = "pending_payment", CreatedAt = now, UpdatedAt = now
            });
        }

        using var response = await ownerClient.PatchAsJsonAsync($"/api/v1/bookings/{bookingId}/status", new { status });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(Jobs(), job => job.Type == jobType && job.Get("bookingId") == bookingId && job.Get("clientId") == clientId);
    }

    private IDeviceRepository Devices() => factory.Services.GetRequiredService<IDeviceRepository>();

    private IReadOnlyCollection<JobMessage> Jobs() => factory.Services.GetRequiredService<InMemoryJobPublisher>().Messages;

    private static string NewToken() => $"fcm-{Guid.NewGuid():N}";

    private async Task<string> PublishedVenueAsync(string ownerId)
    {
        using var scope = factory.Services.CreateScope();
        var venues = scope.ServiceProvider.GetRequiredService<IVenueRepository>();
        var venue = await venues.CreateAsync(new CreateVenueCommand(
            ownerId, "Salón Push", "Push", "Salón para probar notificaciones.", "Calle 2, Querétaro", "Centro",
            [-100.39, 20.59], 150, 30000m, "evento", 5, [], [new VenuePhotoCommand("https://example.test/p.jpg", 0)], Categories, []));
        await venues.PublishAsync(venue.Id, ownerId);
        return venue.Id;
    }

    private async Task<(HttpClient Client, User User)> NewUserAsync(UserRole role)
    {
        var email = $"push-{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@virgo.mx";
        User user;
        using (var scope = factory.Services.CreateScope())
        {
            var clock = scope.ServiceProvider.GetRequiredService<IClock>();
            user = new User
            {
                Id = Guid.NewGuid().ToString("D"), Name = "Push", Email = email, Phone = "+524421234567",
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
