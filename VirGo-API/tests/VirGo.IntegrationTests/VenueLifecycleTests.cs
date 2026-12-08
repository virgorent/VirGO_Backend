using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Application.Common;
using VirGo.Application.Marketplace;
using VirGo.Domain.Auth;
using VirGo.Domain.Marketplace;

namespace VirGo.IntegrationTests;

public sealed class VenueLifecycleTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly string[] Categories = ["Salon"];
    private static readonly string[] NoAmenities = [];
    [Fact]
    public async Task DeleteRejectsActiveBookingsThenSoftDeletesAndCleansOnlySpecifiedReferences()
    {
        var (owner, ownerId, venueId) = await CreateOwnerAndPublishedVenueAsync();
        using (owner)
        {
            using var scope = factory.Services.CreateScope();
            var services = scope.ServiceProvider;
            var clock = services.GetRequiredService<IClock>();
            var today = DateOnly.FromDateTime(clock.UtcNow.AddHours(-6));
            var blockedDate = today.AddDays(30);
            var historicalDate = today.AddDays(-1);
            var quotes = services.GetRequiredService<IQuoteRepository>();
            var bookings = services.GetRequiredService<IBookingRepository>();
            var availability = services.GetRequiredService<IVenueAvailabilityRepository>();
            var favorites = services.GetRequiredService<IFavoriteRepository>();
            var quote = NewQuote(venueId, ownerId, clock.UtcNow);
            await quotes.AddAsync(quote);
            var activeBooking = NewBooking(venueId, ownerId, blockedDate, clock.UtcNow, "pending_payment");
            var historicalBooking = NewBooking(venueId, ownerId, historicalDate, clock.UtcNow, "confirmed");
            await bookings.AddAsync(activeBooking);
            await bookings.AddAsync(historicalBooking);
            var blocked = await availability.AddBlockAsync(venueId, new VenueBlockRequest(blockedDate, "maintenance", null));
            Assert.NotNull(blocked);
            var favorite = new Favorite
            {
                Id = Guid.NewGuid().ToString("D"), UserId = ownerId, TargetType = "venue", TargetId = venueId,
                Name = "Historial del salón", Rating = 0, CreatedAt = clock.UtcNow
            };
            Assert.NotNull(await favorites.AddAsync(favorite));

            // Unpublish is reversible, while DELETE is the one-way soft-delete state.
            using var unpublish = await owner.PostAsync($"/api/v1/venues/{venueId}/unpublish", null);
            Assert.Equal(HttpStatusCode.OK, unpublish.StatusCode);
            Assert.Equal("sent", (await quotes.FindByIdAsync(quote.Id))!.Status);
            using (var body = JsonDocument.Parse(await unpublish.Content.ReadAsStringAsync()))
                Assert.Equal("draft", body.RootElement.GetProperty("status").GetString());
            using var republish = await owner.PostAsync($"/api/v1/venues/{venueId}/publish", null);
            Assert.Equal(HttpStatusCode.OK, republish.StatusCode);

            using var rejected = await owner.DeleteAsync($"/api/v1/venues/{venueId}");
            Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
            Assert.NotNull(await quotes.FindByIdAsync(quote.Id));
            Assert.Single(await favorites.ListAsync(ownerId, PageRequest.First));
            Assert.Contains(await availability.ListAsync(venueId, blockedDate, blockedDate), item => item.Kind == "blocked");
            Assert.Equal(venueId, (await bookings.FindByIdAsync(historicalBooking.Id))!.VenueId);

            Assert.Equal(BookingStatusUpdateResult.Updated,
                await bookings.UpdateStatusAsync(activeBooking.Id, [venueId], "cancelled", clock.UtcNow));
            using var cachedCatalog = await factory.CreateClient().GetAsync("/api/v1/venues");
            using var cachedMine = await owner.GetAsync("/api/v1/venues/mine");
            using var deleted = await owner.DeleteAsync($"/api/v1/venues/{venueId}");
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

            using var mine = await owner.GetAsync("/api/v1/venues/mine");
            using var mineBody = JsonDocument.Parse(await mine.Content.ReadAsStringAsync());
            Assert.DoesNotContain(mineBody.RootElement.GetProperty("data").EnumerateArray(), item => item.GetProperty("id").GetString() == venueId);
            using var catalog = await factory.CreateClient().GetAsync("/api/v1/venues");
            using var catalogBody = JsonDocument.Parse(await catalog.Content.ReadAsStringAsync());
            Assert.DoesNotContain(catalogBody.RootElement.GetProperty("data").EnumerateArray(), item => item.GetProperty("id").GetString() == venueId);
            Assert.Empty(await favorites.ListAsync(ownerId, PageRequest.First));
            Assert.Equal("expired", (await quotes.FindByIdAsync(quote.Id))!.Status);
            Assert.DoesNotContain(await availability.ListAsync(venueId, blockedDate, blockedDate), item => item.Kind == "blocked");
            Assert.Equal("confirmed", (await bookings.FindByIdAsync(historicalBooking.Id))!.Status);
            using var republishDeleted = await owner.PostAsync($"/api/v1/venues/{venueId}/publish", null);
            Assert.Equal(HttpStatusCode.NotFound, republishDeleted.StatusCode);
        }
    }

    [Fact]
    public async Task OnlyOwnerCanUnpublishOrDeleteAndUnpublishRequiresPublishedState()
    {
        var (owner, _, venueId) = await CreateOwnerAndPublishedVenueAsync();
        using (owner)
        {
            var (otherOwner, _) = await CreateRoleClientAsync(UserRole.Owner);
            using (otherOwner)
            using (var hiddenFromOtherOwner = await otherOwner.DeleteAsync($"/api/v1/venues/{venueId}"))
                Assert.Equal(HttpStatusCode.NotFound, hiddenFromOtherOwner.StatusCode);

            var (client, _) = await CreateRoleClientAsync(UserRole.Client);
            using (client)
            using (var forbidden = await client.DeleteAsync($"/api/v1/venues/{venueId}"))
                Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

            using var beforePause = await owner.GetAsync("/api/v1/venues/mine");
            using var beforePauseBody = JsonDocument.Parse(await beforePause.Content.ReadAsStringAsync());
            var publishedAt = beforePauseBody.RootElement.GetProperty("data").EnumerateArray()
                .Single(item => item.GetProperty("id").GetString() == venueId).GetProperty("publishedAt").GetString();
            Assert.False(string.IsNullOrWhiteSpace(publishedAt));
            using var unpublish = await owner.PostAsync($"/api/v1/venues/{venueId}/unpublish", null);
            Assert.Equal(HttpStatusCode.OK, unpublish.StatusCode);
            using var pausedMine = await owner.GetAsync("/api/v1/venues/mine");
            using var pausedBody = JsonDocument.Parse(await pausedMine.Content.ReadAsStringAsync());
            var paused = pausedBody.RootElement.GetProperty("data").EnumerateArray()
                .Single(item => item.GetProperty("id").GetString() == venueId);
            Assert.Equal("draft", paused.GetProperty("status").GetString());
            Assert.Equal(publishedAt, paused.GetProperty("publishedAt").GetString());
            using var repeated = await owner.PostAsync($"/api/v1/venues/{venueId}/unpublish", null);
            Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);
        }
    }

    private async Task<(HttpClient Client, string OwnerId, string VenueId)> CreateOwnerAndPublishedVenueAsync()
    {
        var (client, ownerId) = await CreateRoleClientAsync(UserRole.Owner);
        using var create = await client.PostAsJsonAsync("/api/v1/venues", new
        {
            name = "Venue Lifecycle",
            shortName = "Lifecycle",
            description = "Salón creado para verificar el ciclo de publicación y baja lógica.",
            address = "Centro, Querétaro",
            zone = "Centro",
            capacity = 80,
            price = new { @base = 1200m, unit = "hour", minHours = 2 },
            services = Array.Empty<object>(),
            photos = new[] { new { url = "https://example.test/retained-photo.jpg", order = 0 } },
            categories = Categories,
            amenities = NoAmenities
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var created = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        var venueId = created.RootElement.GetProperty("id").GetString()!;
        using var publish = await client.PostAsync($"/api/v1/venues/{venueId}/publish", null);
        Assert.Equal(HttpStatusCode.OK, publish.StatusCode);
        return (client, ownerId, venueId);
    }

    private async Task<(HttpClient Client, string UserId)> CreateRoleClientAsync(UserRole role)
    {
        var userId = Guid.NewGuid().ToString("D");
        var email = $"venue-lifecycle-{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@virgo.mx";
        using (var scope = factory.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            var users = services.GetRequiredService<IUserRepository>();
            var hasher = services.GetRequiredService<IPasswordHasher>();
            var clock = services.GetRequiredService<IClock>();
            var owner = new User
            {
                Id = userId, Name = $"Venue Lifecycle {role}", Email = email, Phone = "+525500000000",
                PasswordHash = string.Empty, Role = role, CreatedAt = clock.UtcNow, UpdatedAt = clock.UtcNow
            };
            owner.PasswordHash = hasher.Hash(owner, "Strong-password-123");
            await users.AddAsync(owner);
        }

        var client = factory.CreateClient();
        using (var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "Strong-password-123" }))
        {
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            using var body = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.RootElement.GetProperty("accessToken").GetString());
        }

        return (client, userId);
    }

    private static Quote NewQuote(string venueId, string clientId, DateTime now) => new()
    {
        Id = Guid.NewGuid().ToString("D"), ClientId = clientId, ClientName = "Cliente",
        TargetType = "venue", TargetId = venueId, TargetName = "Venue Lifecycle", EventType = "Boda",
        EventDate = now.AddDays(30).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Guests = 50,
        RequestedServices = [], Status = "sent", CreatedAt = now, UpdatedAt = now
    };

    private static Booking NewBooking(string venueId, string clientId, DateOnly date, DateTime now, string status) => new()
    {
        Id = Guid.NewGuid().ToString("D"), ClientId = clientId, IdempotencyKey = Guid.NewGuid().ToString("D"),
        ClientName = "Cliente", VenueId = venueId, VenueName = "Venue Lifecycle",
        Date = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Hours = 3, Total = 3000m,
        Deposit = 900m, Folio = $"VG-{now.Year}-LIFE{Guid.NewGuid():N}"[..20], Status = status,
        CreatedAt = now, UpdatedAt = now
    };
}
