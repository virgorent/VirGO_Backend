using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Application.Marketplace;
using VirGo.Domain.Auth;
using VirGo.Domain.Marketplace;
using Xunit;

namespace VirGo.IntegrationTests;

public sealed class ReviewsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "Strong-password-123";
    private static readonly string[] VenueCategories = ["Salon"];

    [Fact]
    public async Task ClientCanCreateReviewAndVenueOwnerCanReply()
    {
        var (owner, _) = await NewUserAsync(UserRole.Owner);
        var venueId = await CreatePublishedVenueAsync(owner);
        var (client, clientUser) = await NewUserAsync(UserRole.Client);
        await AddBookingAsync(clientUser, venueId, "confirmed", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)));

        // Calentar la entrada de detalle para verificar que una reseña invalida el rating en caché.
        using var initialDetail = await factory.CreateClient().GetAsync($"/api/v1/venues/{venueId}");
        Assert.Equal(HttpStatusCode.OK, initialDetail.StatusCode);

        using var created = await client.PostAsJsonAsync("/api/v1/reviews", new
        {
            targetType = "venue",
            targetId = venueId,
            bookingId = LastBookingId,
            stars = 5,
            text = "Todo excelente"
        });
        using var createdBody = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("Todo excelente", createdBody.RootElement.GetProperty("text").GetString());
        Assert.Equal("Reviews Client", createdBody.RootElement.GetProperty("authorName").GetString());
        Assert.Equal(5, createdBody.RootElement.GetProperty("stars").GetInt32());
        Assert.True(createdBody.RootElement.GetProperty("createdAt").GetString() is not null);
        Assert.False(createdBody.RootElement.TryGetProperty("authorId", out _));
        var reviewId = createdBody.RootElement.GetProperty("id").GetString()!;

        using var clientReply = await client.PostAsJsonAsync($"/api/v1/reviews/{reviewId}/reply", new { text = "No autorizado" });
        Assert.Equal(HttpStatusCode.Forbidden, clientReply.StatusCode);
        using var anonymous = factory.CreateClient();
        using var anonymousReply = await anonymous.PostAsJsonAsync($"/api/v1/reviews/{reviewId}/reply", new { text = "Sin sesión" });
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousReply.StatusCode);
        Assert.Equal("application/problem+json", anonymousReply.Content.Headers.ContentType?.MediaType);

        var (otherOwner, _) = await NewUserAsync(UserRole.Owner);
        using var foreignReply = await otherOwner.PostAsJsonAsync($"/api/v1/reviews/{reviewId}/reply", new { text = "No soy el dueño" });
        Assert.Equal(HttpStatusCode.NotFound, foreignReply.StatusCode);

        using var publicReviews = await factory.CreateClient().GetAsync($"/api/v1/venues/{venueId}/reviews");
        using var publicBody = JsonDocument.Parse(await publicReviews.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, publicReviews.StatusCode);
        Assert.Equal(5m, publicBody.RootElement.GetProperty("rating").GetDecimal());
        Assert.Equal(1, publicBody.RootElement.GetProperty("count").GetInt32());
        Assert.Equal(1, publicBody.RootElement.GetProperty("page").GetProperty("number").GetInt32());
        Assert.Equal(100, publicBody.RootElement.GetProperty("page").GetProperty("size").GetInt32());
        var review = Assert.Single(publicBody.RootElement.GetProperty("data").EnumerateArray());
        Assert.Equal(reviewId, review.GetProperty("id").GetString());
        Assert.Equal("Todo excelente", review.GetProperty("text").GetString());
        Assert.False(review.TryGetProperty("authorId", out _));

        using var reply = await owner.PostAsJsonAsync($"/api/v1/reviews/{reviewId}/reply", new { text = "¡Gracias por visitarnos!" });
        using var replyBody = JsonDocument.Parse(await reply.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, reply.StatusCode);
        Assert.Equal("¡Gracias por visitarnos!", replyBody.RootElement.GetProperty("reply").GetProperty("text").GetString());
        Assert.True(replyBody.RootElement.GetProperty("reply").GetProperty("at").GetString() is not null);

        using var updateReply = await owner.PostAsJsonAsync($"/api/v1/reviews/{reviewId}/reply", new { text = "¡Te esperamos de nuevo!" });
        using var updateBody = JsonDocument.Parse(await updateReply.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, updateReply.StatusCode);
        Assert.Equal("¡Te esperamos de nuevo!", updateBody.RootElement.GetProperty("reply").GetProperty("text").GetString());

        using var invalidReply = await owner.PostAsJsonAsync($"/api/v1/reviews/{reviewId}/reply", new { text = new string('x', 1500) });
        Assert.Equal(HttpStatusCode.BadRequest, invalidReply.StatusCode);
        using var invalidReplyBody = JsonDocument.Parse(await invalidReply.Content.ReadAsStringAsync());
        Assert.True(invalidReplyBody.RootElement.GetProperty("errors").TryGetProperty("text", out _));

        using var boundaryReply = await owner.PostAsJsonAsync($"/api/v1/reviews/{reviewId}/reply", new { text = new string('a', 1000) });
        Assert.Equal(HttpStatusCode.OK, boundaryReply.StatusCode);
        using var overBoundaryReply = await owner.PostAsJsonAsync($"/api/v1/reviews/{reviewId}/reply", new { text = new string('a', 1001) });
        Assert.Equal(HttpStatusCode.BadRequest, overBoundaryReply.StatusCode);

    }

    [Fact]
    public async Task PublicReviewsReturnNotFoundForInvalidOrUnpublishedVenues()
    {
        using var anonymous = factory.CreateClient();
        using var invalidId = await anonymous.GetAsync("/api/v1/venues/no-es-uuid/reviews");
        Assert.Equal(HttpStatusCode.NotFound, invalidId.StatusCode);

        var (owner, _) = await NewUserAsync(UserRole.Owner);
        var unpublishedVenueId = await CreateVenueAsync(owner);
        using var unpublished = await anonymous.GetAsync($"/api/v1/venues/{unpublishedVenueId}/reviews");
        Assert.Equal(HttpStatusCode.NotFound, unpublished.StatusCode);
    }

    [Fact]
    public async Task ReviewCreationRequiresClientAuthentication()
    {
        using var anonymous = factory.CreateClient();
        using var anonymousResponse = await anonymous.PostAsJsonAsync("/api/v1/reviews", new { targetType = "venue", targetId = Guid.NewGuid(), bookingId = Guid.NewGuid(), stars = 5, text = "Review" });
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        var (owner, _) = await NewUserAsync(UserRole.Owner);
        using var ownerResponse = await owner.PostAsJsonAsync("/api/v1/reviews", new { targetType = "venue", targetId = Guid.NewGuid(), bookingId = Guid.NewGuid(), stars = 5, text = "Review" });
        Assert.Equal(HttpStatusCode.Forbidden, ownerResponse.StatusCode);
    }

    [Fact]
    public async Task DuplicateReviewReturns409WithoutIncrementingRatingTwice()
    {
        var (owner, _) = await NewUserAsync(UserRole.Owner);
        var venueId = await CreatePublishedVenueAsync(owner);
        var (client, clientUser) = await NewUserAsync(UserRole.Client);
        var bookingId = await AddBookingAsync(clientUser, venueId, "confirmed", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-3)));
        var request = new { targetType = "venue", targetId = venueId, bookingId, stars = 4, text = "Buen servicio" };

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => client.PostAsJsonAsync("/api/v1/reviews", request)));
        try
        {
            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
            Assert.Equal(7, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        }
        finally
        {
            foreach (var response in responses) response.Dispose();
        }

        using var list = await factory.CreateClient().GetAsync($"/api/v1/venues/{venueId}/reviews");
        using var body = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        Assert.Equal(1, body.RootElement.GetProperty("count").GetInt32());
        Assert.Single(body.RootElement.GetProperty("data").EnumerateArray());
    }

    [Fact]
    public async Task RatingAverageAndCountTrackDistinctReviewers()
    {
        var (owner, _) = await NewUserAsync(UserRole.Owner);
        var venueId = await CreatePublishedVenueAsync(owner);
        var (firstClient, firstUser) = await NewUserAsync(UserRole.Client);
        var (secondClient, secondUser) = await NewUserAsync(UserRole.Client);
        var firstBooking = await AddBookingAsync(firstUser, venueId, "confirmed", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-3)));
        var secondBooking = await AddBookingAsync(secondUser, venueId, "confirmed", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)));

        using var first = await firstClient.PostAsJsonAsync("/api/v1/reviews", new { targetType = "venue", targetId = venueId, bookingId = firstBooking, stars = 5, text = "Excelente" });
        using var second = await secondClient.PostAsJsonAsync("/api/v1/reviews", new { targetType = "venue", targetId = venueId, bookingId = secondBooking, stars = 3, text = "Bueno" });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);

        using var list = await factory.CreateClient().GetAsync($"/api/v1/venues/{venueId}/reviews");
        using var body = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        Assert.Equal(4m, body.RootElement.GetProperty("rating").GetDecimal());
        Assert.Equal(2, body.RootElement.GetProperty("count").GetInt32());
        Assert.Equal(2, body.RootElement.GetProperty("data").GetArrayLength());
    }

    [Fact]
    public async Task AccountDeletionRemovesTheirReviewAndRecalculatesVenueRating()
    {
        var (owner, _) = await NewUserAsync(UserRole.Owner);
        var venueId = await CreatePublishedVenueAsync(owner);
        var (client, clientUser) = await NewUserAsync(UserRole.Client);
        var bookingId = await AddBookingAsync(clientUser, venueId, "confirmed", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)));
        using var create = await client.PostAsJsonAsync("/api/v1/reviews", new { targetType = "venue", targetId = venueId, bookingId, stars = 5, text = "Muy bueno" });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);

        using var delete = await client.DeleteAsync("/api/v1/users/me");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        using var list = await factory.CreateClient().GetAsync($"/api/v1/venues/{venueId}/reviews");
        using var body = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        Assert.Equal(0m, body.RootElement.GetProperty("rating").GetDecimal());
        Assert.Equal(0, body.RootElement.GetProperty("count").GetInt32());
        Assert.Empty(body.RootElement.GetProperty("data").EnumerateArray());
    }

    [Fact]
    public async Task ReviewRequiresAnOwnedConfirmedPastBookingForTheSameVenue()
    {
        var (owner, _) = await NewUserAsync(UserRole.Owner);
        var venueId = await CreatePublishedVenueAsync(owner);
        var otherVenueId = await CreatePublishedVenueAsync(owner);
        var (client, clientUser) = await NewUserAsync(UserRole.Client);
        var (otherClient, _) = await NewUserAsync(UserRole.Client);
        var bookingId = await AddBookingAsync(clientUser, venueId, "confirmed", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)));
        var foreignBookingId = await AddBookingAsync(clientUser, venueId, "confirmed", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)), clientId: Guid.NewGuid().ToString("D"));
        var futureBookingId = await AddBookingAsync(clientUser, venueId, "confirmed", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)));
        var pendingBookingId = await AddBookingAsync(clientUser, venueId, "pending_payment", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)));

        using var wrongVenue = await client.PostAsJsonAsync("/api/v1/reviews", new { targetType = "venue", targetId = otherVenueId, bookingId, stars = 5, text = "Salón equivocado" });
        using var wrongOwner = await otherClient.PostAsJsonAsync("/api/v1/reviews", new { targetType = "venue", targetId = venueId, bookingId, stars = 5, text = "No es mi reservación" });
        using var foreignBooking = await client.PostAsJsonAsync("/api/v1/reviews", new { targetType = "venue", targetId = venueId, bookingId = foreignBookingId, stars = 5, text = "Reservación ajena" });
        using var future = await client.PostAsJsonAsync("/api/v1/reviews", new { targetType = "venue", targetId = venueId, bookingId = futureBookingId, stars = 5, text = "Evento futuro" });
        using var pending = await client.PostAsJsonAsync("/api/v1/reviews", new { targetType = "venue", targetId = venueId, bookingId = pendingBookingId, stars = 5, text = "No confirmado" });

        Assert.Equal(HttpStatusCode.BadRequest, wrongVenue.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, wrongOwner.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreignBooking.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, future.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, pending.StatusCode);
    }

    [Fact]
    public async Task ReviewValidationReturnsPerFieldProblemDetails()
    {
        var (owner, _) = await NewUserAsync(UserRole.Owner);
        var venueId = await CreatePublishedVenueAsync(owner);
        var (client, clientUser) = await NewUserAsync(UserRole.Client);
        var bookingId = await AddBookingAsync(clientUser, venueId, "confirmed", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)));

        using var invalid = await client.PostAsJsonAsync("/api/v1/reviews", new
        {
            targetType = "provider",
            targetId = "not-a-uuid",
            bookingId,
            stars = 6,
            text = new string('x', 1500)
        });

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal("application/problem+json", invalid.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await invalid.Content.ReadAsStringAsync());
        var errors = body.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("targetType", out _));
        Assert.True(errors.TryGetProperty("targetId", out _));
        Assert.True(errors.TryGetProperty("stars", out _));
        Assert.True(errors.TryGetProperty("text", out _));
        Assert.True(body.RootElement.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task ReviewTextAccepts1000CharactersAndRejects1001()
    {
        var (owner, _) = await NewUserAsync(UserRole.Owner);
        var venueId = await CreatePublishedVenueAsync(owner);
        var (client, clientUser) = await NewUserAsync(UserRole.Client);
        var bookingId = await AddBookingAsync(clientUser, venueId, "confirmed", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)));

        using var atLimit = await client.PostAsJsonAsync("/api/v1/reviews", new { targetType = "venue", targetId = venueId, bookingId, stars = 1, text = new string('a', 1000) });
        using var overLimit = await client.PostAsJsonAsync("/api/v1/reviews", new { targetType = "venue", targetId = venueId, bookingId, stars = 1, text = new string('a', 1001) });

        Assert.Equal(HttpStatusCode.Created, atLimit.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, overLimit.StatusCode);
        using var errorBody = JsonDocument.Parse(await overLimit.Content.ReadAsStringAsync());
        Assert.True(errorBody.RootElement.GetProperty("errors").TryGetProperty("text", out _));
    }

    [Fact]
    public async Task AuthorCanEditAndDeleteOwnReviewAndRatingIsRecalculated()
    {
        var (owner, _) = await NewUserAsync(UserRole.Owner);
        var venueId = await CreatePublishedVenueAsync(owner);
        var (client, clientUser) = await NewUserAsync(UserRole.Client);
        var (other, _) = await NewUserAsync(UserRole.Client);
        using var anonymous = factory.CreateClient();
        await AddBookingAsync(clientUser, venueId, "confirmed", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)));
        var bookingId = LastBookingId;
        using var created = await client.PostAsJsonAsync("/api/v1/reviews", new { targetType = "venue", targetId = venueId, bookingId, stars = 5, text = "Todo excelente" });
        var reviewId = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetString();
        using var reply = await owner.PostAsJsonAsync($"/api/v1/reviews/{reviewId}/reply", new { text = "¡Gracias!" });

        using var mineList = await client.GetAsync($"/api/v1/venues/{venueId}/reviews");
        using var otherList = await other.GetAsync($"/api/v1/venues/{venueId}/reviews");
        using var publicList = await anonymous.GetAsync($"/api/v1/venues/{venueId}/reviews");
        Assert.True(Assert.Single(JsonDocument.Parse(await mineList.Content.ReadAsStringAsync()).RootElement.GetProperty("data").EnumerateArray()).GetProperty("mine").GetBoolean());
        Assert.False(Assert.Single(JsonDocument.Parse(await otherList.Content.ReadAsStringAsync()).RootElement.GetProperty("data").EnumerateArray()).GetProperty("mine").GetBoolean());
        Assert.False(Assert.Single(JsonDocument.Parse(await publicList.Content.ReadAsStringAsync()).RootElement.GetProperty("data").EnumerateArray()).GetProperty("mine").GetBoolean());

        using var noToken = await anonymous.PatchAsJsonAsync($"/api/v1/reviews/{reviewId}", new { stars = 1 });
        using var foreign = await other.PatchAsJsonAsync($"/api/v1/reviews/{reviewId}", new { stars = 1 });
        using var ownerEdit = await owner.PatchAsJsonAsync($"/api/v1/reviews/{reviewId}", new { stars = 1 });
        using var empty = await client.PatchAsJsonAsync($"/api/v1/reviews/{reviewId}", new { });
        using var invalid = await client.PatchAsJsonAsync($"/api/v1/reviews/{reviewId}", new { stars = 6, text = new string('a', 1500) });
        using var edited = await client.PatchAsJsonAsync($"/api/v1/reviews/{reviewId}", new { stars = 3, text = "Bien, pero tardaron" });
        using var editedBody = JsonDocument.Parse(await edited.Content.ReadAsStringAsync());
        using var afterEdit = await anonymous.GetAsync($"/api/v1/venues/{venueId}/reviews");
        using var afterEditBody = JsonDocument.Parse(await afterEdit.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, ownerEdit.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal(3, editedBody.RootElement.GetProperty("stars").GetInt32());
        Assert.Equal("Bien, pero tardaron", editedBody.RootElement.GetProperty("text").GetString());
        Assert.Equal("¡Gracias!", editedBody.RootElement.GetProperty("reply").GetProperty("text").GetString());
        Assert.True(editedBody.RootElement.GetProperty("mine").GetBoolean());
        Assert.Equal(3m, afterEditBody.RootElement.GetProperty("rating").GetDecimal());
        Assert.Equal(1, afterEditBody.RootElement.GetProperty("count").GetInt32());

        using var foreignDelete = await other.DeleteAsync($"/api/v1/reviews/{reviewId}");
        using var deleted = await client.DeleteAsync($"/api/v1/reviews/{reviewId}");
        using var again = await client.DeleteAsync($"/api/v1/reviews/{reviewId}");
        using var afterDelete = await anonymous.GetAsync($"/api/v1/venues/{venueId}/reviews");
        using var afterDeleteBody = JsonDocument.Parse(await afterDelete.Content.ReadAsStringAsync());
        using var recreated = await client.PostAsJsonAsync("/api/v1/reviews", new { targetType = "venue", targetId = venueId, bookingId, stars = 4, text = "Otra vez" });

        Assert.Equal(HttpStatusCode.NotFound, foreignDelete.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Equal(0m, afterDeleteBody.RootElement.GetProperty("rating").GetDecimal());
        Assert.Equal(0, afterDeleteBody.RootElement.GetProperty("count").GetInt32());
        Assert.Empty(afterDeleteBody.RootElement.GetProperty("data").EnumerateArray());
        Assert.Equal(HttpStatusCode.Created, recreated.StatusCode);
    }

    private string LastBookingId { get; set; } = string.Empty;

    private async Task<string> AddBookingAsync(User user, string venueId, string status, DateOnly date, string? clientId = null)
    {
        var bookingId = Guid.NewGuid().ToString("D");
        using var scope = factory.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IBookingRepository>();
        await repository.AddAsync(new Booking
        {
            Id = bookingId,
            ClientId = clientId ?? user.Id,
            IdempotencyKey = Guid.NewGuid().ToString("N"),
            ClientName = user.Name,
            VenueId = venueId,
            VenueName = "Salón de pruebas",
            Date = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Hours = 4,
            Total = 10000m,
            Deposit = 3000m,
            Folio = $"VG-{DateTime.UtcNow.Year}-REV-{Guid.NewGuid():N}"[..18],
            Status = status,
            CreatedAt = DateTime.UtcNow.AddDays(-10),
            UpdatedAt = DateTime.UtcNow.AddDays(-10)
        });
        LastBookingId = bookingId;
        return bookingId;
    }

    private static async Task<string> CreatePublishedVenueAsync(HttpClient owner)
    {
        var venueId = await CreateVenueAsync(owner);
        using var published = await owner.PostAsync($"/api/v1/venues/{venueId}/publish", content: null);
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        return venueId;
    }

    private static async Task<string> CreateVenueAsync(HttpClient owner)
    {
        using var created = await owner.PostAsJsonAsync("/api/v1/venues", new
        {
            name = $"Salón de reseñas {Guid.NewGuid():N}"[..26],
            shortName = "Reseñas",
            description = "Salón de pruebas para las reseñas de eventos.",
            address = "Centro, Querétaro",
            zone = "Centro",
            capacity = 120,
            price = new { @base = 50000m, unit = "day", minHours = 4 },
            services = Array.Empty<object>(),
            photos = Array.Empty<object>(),
            categories = VenueCategories,
            amenities = Array.Empty<string>()
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdBody = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        return createdBody.RootElement.GetProperty("id").GetString()!;
    }

    private async Task<(HttpClient Client, User User)> NewUserAsync(UserRole role)
    {
        var email = $"reviews-{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@virgo.mx";
        User user;
        using (var scope = factory.Services.CreateScope())
        {
            var clock = scope.ServiceProvider.GetRequiredService<IClock>();
            user = new User
            {
                Id = Guid.NewGuid().ToString("D"),
                Name = $"Reviews {role}",
                Email = email,
                Phone = "+525500000000",
                PasswordHash = string.Empty,
                Role = role,
                CreatedAt = clock.UtcNow,
                UpdatedAt = clock.UtcNow
            };
            user.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Hash(user, Password);
            await scope.ServiceProvider.GetRequiredService<IUserRepository>().AddAsync(user);
        }

        var client = factory.CreateClient();
        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password });
        using var body = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.RootElement.GetProperty("accessToken").GetString());
        return (client, user);
    }
}
