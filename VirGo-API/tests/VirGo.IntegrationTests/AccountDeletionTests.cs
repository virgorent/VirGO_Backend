using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Application.Events;
using VirGo.Application.Marketplace;
using VirGo.Application.Media;
using VirGo.Domain.Auth;
using VirGo.Domain.Events;
using VirGo.Domain.Marketplace;
using VirGo.Infrastructure.Media;
using Xunit;

namespace VirGo.IntegrationTests;

// Spec 018 v1.1.0: borrado definitivo de la cuenta.
public sealed class AccountDeletionTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "Strong-password-123";
    private const string SeedVenueId = "11111111-1111-4111-8111-111111111111";

    [Fact]
    public async Task ClientDeletionRemovesPersonalDataAndKeepsAnonymousHistoryForTheOwner()
    {
        var (client, user) = await NewUserAsync(UserRole.Client);
        var eventId = await AddEventAsync(user.Id);
        var openQuote = await AddQuoteAsync(user.Id, SeedVenueId, "sent", "Llámame al 4421234567");
        var closedQuote = await AddQuoteAsync(user.Id, SeedVenueId, "accepted", null);
        var pastBooking = await AddBookingAsync(user.Id, SeedVenueId, "2020-01-10", "confirmed");

        using var response = await client.DeleteAsync("/api/v1/users/me");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        Assert.Null(await scope.ServiceProvider.GetRequiredService<IUserRepository>().FindByIdAsync(user.Id));
        Assert.Null(await scope.ServiceProvider.GetRequiredService<IEventRepository>().FindForOwnerAsync(eventId, user.Id));

        var quotes = scope.ServiceProvider.GetRequiredService<IQuoteRepository>();
        var expired = await quotes.FindByIdAsync(openQuote);
        Assert.Equal("expired", expired!.Status);
        Assert.Equal(DeletedAccount.DisplayName, expired.ClientName);
        Assert.NotEqual(user.Id, expired.ClientId);
        Assert.Null(expired.Message);
        Assert.Equal("accepted", (await quotes.FindByIdAsync(closedQuote))!.Status);

        var owner = await scope.ServiceProvider.GetRequiredService<IBookingRepository>().FindVisibleAsync(pastBooking, "nobody", [SeedVenueId]);
        Assert.Equal(DeletedAccount.DisplayName, owner!.ClientName);
        Assert.NotEqual(user.Id, owner.ClientId);
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<IBookingRepository>().ListVisibleAsync(user.Id, []));
    }

    [Fact]
    public async Task DeletedEmailCanRegisterAgain()
    {
        var (client, user) = await NewUserAsync(UserRole.Client);
        using var deleted = await client.DeleteAsync("/api/v1/users/me");

        using var anonymous = factory.CreateClient();
        using var register = await anonymous.PostAsJsonAsync("/api/v1/auth/register", new { name = "Otra vez", email = user.Email, password = Password, phone = "+524421234567" });
        using var oldLogin = await anonymous.PostAsJsonAsync("/api/v1/auth/login", new { email = user.Email, password = "Strong-password-999" });

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
    }

    [Theory]
    [InlineData("confirmed")]
    [InlineData("pending_payment")]
    public async Task ClientWithUpcomingBookingGets409AndKeepsTheAccount(string status)
    {
        var (client, user) = await NewUserAsync(UserRole.Client);
        await AddBookingAsync(user.Id, SeedVenueId, DateTime.UtcNow.AddDays(30).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), status);

        using var response = await client.DeleteAsync("/api/v1/users/me");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var scope = factory.Services.CreateScope();
        Assert.NotNull(await scope.ServiceProvider.GetRequiredService<IUserRepository>().FindByIdAsync(user.Id));
    }

    [Fact]
    public async Task CancelledUpcomingBookingDoesNotBlockDeletion()
    {
        var (client, user) = await NewUserAsync(UserRole.Client);
        await AddBookingAsync(user.Id, SeedVenueId, DateTime.UtcNow.AddDays(30).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "cancelled");

        using var response = await client.DeleteAsync("/api/v1/users/me");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task OwnerWithUpcomingBookingAtTheirVenueGets409()
    {
        var (client, owner) = await NewUserAsync(UserRole.Owner);
        var venueId = await AddPublishedVenueAsync(owner.Id);
        await AddBookingAsync(Guid.NewGuid().ToString("D"), venueId, DateTime.UtcNow.AddDays(10).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "confirmed");

        using var response = await client.DeleteAsync("/api/v1/users/me");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task OwnerDeletionRemovesVenuesFromTheCatalogAndExpiresOpenQuotes()
    {
        var (client, owner) = await NewUserAsync(UserRole.Owner);
        var venueId = await AddPublishedVenueAsync(owner.Id);
        var otherClient = Guid.NewGuid().ToString("D");
        var openQuote = await AddQuoteAsync(otherClient, venueId, "answered", null);
        var pastBooking = await AddBookingAsync(otherClient, venueId, "2020-03-01", "confirmed");
        using var anonymous = factory.CreateClient();
        using var before = await anonymous.GetAsync($"/api/v1/venues/{venueId}");

        using var response = await client.DeleteAsync("/api/v1/users/me");
        using var after = await anonymous.GetAsync($"/api/v1/venues/{venueId}");

        Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, after.StatusCode);
        using var scope = factory.Services.CreateScope();
        var quote = await scope.ServiceProvider.GetRequiredService<IQuoteRepository>().FindByIdAsync(openQuote);
        Assert.Equal("expired", quote!.Status);
        Assert.Equal(otherClient, quote.ClientId);
        // La reserva pasada sigue en el historial del cliente, con el nombre del salón guardado en ella.
        var booking = await scope.ServiceProvider.GetRequiredService<IBookingRepository>().FindVisibleAsync(pastBooking, otherClient, []);
        Assert.Equal("Salón por borrar", booking!.VenueName);
    }

    [Fact]
    public async Task DeleteWithoutTokenIs401()
    {
        using var client = factory.CreateClient();
        using var response = await client.DeleteAsync("/api/v1/users/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<string> AddEventAsync(string ownerId)
    {
        using var scope = factory.Services.CreateScope();
        var now = DateTime.UtcNow;
        var item = await scope.ServiceProvider.GetRequiredService<IEventRepository>().CreateAsync(new VirGoEvent
        {
            Id = Guid.NewGuid().ToString("D"), OwnerId = ownerId, Name = "Mi boda", EventType = "Boda", Date = "2027-10-10",
            Guests = 100, Budget = 90000m, Hours = 6, CreatedAt = now, UpdatedAt = now
        });
        return item.Id;
    }

    private async Task<string> AddQuoteAsync(string clientId, string venueId, string status, string? message)
    {
        using var scope = factory.Services.CreateScope();
        var id = Guid.NewGuid().ToString("D");
        var now = DateTime.UtcNow;
        await scope.ServiceProvider.GetRequiredService<IQuoteRepository>().AddAsync(new Quote
        {
            Id = id, ClientId = clientId, ClientName = "Ana Cliente", TargetType = "venue", TargetId = venueId, TargetName = "Salón",
            EventType = "Boda", EventDate = "2027-10-10", Guests = 100, RequestedServices = [], Message = message,
            Response = status is "answered" or "accepted" ? new QuoteResponse { Total = 50000m } : null,
            Status = status, CreatedAt = now, UpdatedAt = now
        });
        return id;
    }

    private async Task<string> AddBookingAsync(string clientId, string venueId, string date, string status)
    {
        using var scope = factory.Services.CreateScope();
        var id = Guid.NewGuid().ToString("D");
        var now = DateTime.UtcNow;
        await scope.ServiceProvider.GetRequiredService<IBookingRepository>().AddAsync(new Booking
        {
            Id = id, ClientId = clientId, IdempotencyKey = Guid.NewGuid().ToString("N"), ClientName = "Ana Cliente", VenueId = venueId,
            VenueName = "Salón por borrar", Date = date, Hours = 5, Total = 50000m, Deposit = 10000m,
            Folio = $"VG-{Guid.NewGuid():N}"[..12], Status = status, CreatedAt = now, UpdatedAt = now
        });
        return id;
    }

    private async Task<string> AddPublishedVenueAsync(string ownerId)
    {
        using var scope = factory.Services.CreateScope();
        var venues = scope.ServiceProvider.GetRequiredService<IVenueRepository>();
        var venue = await venues.CreateAsync(new CreateVenueCommand(
            ownerId, "Salón por borrar", "Por borrar", "Salón de prueba para el borrado de cuenta.", "Calle 1, Querétaro", "Centro",
            [-100.39, 20.59], 150, 30000m, "evento", 5, [], [new VenuePhotoCommand("https://example.test/a.jpg", 0)], ["Bodas"], []));
        await venues.PublishAsync(venue.Id, ownerId);
        return venue.Id;
    }

    [Fact]
    public async Task DeletionRemovesTheOwnersPhotosAndKeepsOthers()
    {
        var (client, user) = await NewUserAsync(UserRole.Owner);
        var (_, other) = await NewUserAsync(UserRole.Owner);
        var storage = factory.Services.GetRequiredService<InMemoryMediaStorage>();
        var mine = $"uploads/venues/{UploadHandler.Owner(user.Id)}/{Guid.NewGuid():N}.jpg";
        var minePending = $"pending/floor-plans/{UploadHandler.Owner(user.Id)}/{Guid.NewGuid():N}.png";
        var theirs = $"uploads/venues/{UploadHandler.Owner(other.Id)}/{Guid.NewGuid():N}.jpg";
        foreach (var key in new[] { mine, minePending, theirs }) storage.Put(key, [0xFF, 0xD8, 0xFF]);

        using var response = await client.DeleteAsync("/api/v1/users/me");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(storage.Contains(mine));
        Assert.False(storage.Contains(minePending));
        Assert.True(storage.Contains(theirs));
    }

    private async Task<(HttpClient Client, User User)> NewUserAsync(UserRole role)
    {
        var email = $"borrar-{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@virgo.mx";
        User user;
        using (var scope = factory.Services.CreateScope())
        {
            var clock = scope.ServiceProvider.GetRequiredService<IClock>();
            user = new User
            {
                Id = Guid.NewGuid().ToString("D"), Name = "Por borrar", Email = email, Phone = "+524421234567",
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
