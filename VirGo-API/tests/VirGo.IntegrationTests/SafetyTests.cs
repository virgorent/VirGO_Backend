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

// Spec 113: denunciar, bloquear, editar perfil y cambiar contraseña.
public sealed class SafetyTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "Strong-password-123";
    private static readonly string[] Categories = ["Bodas"];

    [Fact]
    public async Task ReportsRequireASession()
    {
        using var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/reports", new { targetType = "user", targetId = Guid.NewGuid(), reason = "spam" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AnyRoleCanReportAPersonAndTheSameReportIsNotDuplicated()
    {
        var (owner, _) = await NewUserAsync(UserRole.Owner);
        var (_, target) = await NewUserAsync(UserRole.Client);

        using var first = await owner.PostAsJsonAsync("/api/v1/reports", new { targetType = "user", targetId = target.Id, reason = "harassment", details = "Me insulta." });
        using var second = await owner.PostAsJsonAsync("/api/v1/reports", new { targetType = "user", targetId = target.Id, reason = "spam" });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(await IdAsync(first), await IdAsync(second));
    }

    [Fact]
    public async Task ContentCanBeReported()
    {
        var (client, _) = await NewUserAsync(UserRole.Client);
        using var response = await client.PostAsJsonAsync("/api/v1/reports", new { targetType = "message", targetId = Guid.NewGuid(), reason = "inappropriate" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [InlineData("event", "00000000-0000-0000-0000-000000000001", "spam", null, "targetType")]
    [InlineData("user", "no-es-uuid", "spam", null, "targetId")]
    [InlineData("user", "00000000-0000-0000-0000-000000000001", "odio", null, "reason")]
    [InlineData("message", "00000000-0000-0000-0000-000000000001", "other", 501, "details")]
    public async Task InvalidReportsAre400(string targetType, string targetId, string reason, int? detailsLength, string field)
    {
        var (client, _) = await NewUserAsync(UserRole.Client);
        var details = detailsLength is null ? null : new string('a', detailsLength.Value);

        using var response = await client.PostAsJsonAsync("/api/v1/reports", new { targetType, targetId, reason, details });

        await AssertFieldErrorAsync(response, field);
    }

    [Fact]
    public async Task ReportingAMissingPersonIs404AndYourselfIs400()
    {
        var (client, user) = await NewUserAsync(UserRole.Client);

        using var missing = await client.PostAsJsonAsync("/api/v1/reports", new { targetType = "user", targetId = Guid.NewGuid(), reason = "spam" });
        using var self = await client.PostAsJsonAsync("/api/v1/reports", new { targetType = "user", targetId = user.Id, reason = "spam" });

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        await AssertFieldErrorAsync(self, "targetId");
    }

    [Fact]
    public async Task BlockingIsIdempotentListedAndReversible()
    {
        var (client, _) = await NewUserAsync(UserRole.Client);
        var (_, other) = await NewUserAsync(UserRole.Owner);

        using var first = await client.PostAsJsonAsync("/api/v1/blocks", new { userId = other.Id });
        using var second = await client.PostAsJsonAsync("/api/v1/blocks", new { userId = other.Id });
        using var list = JsonDocument.Parse(await client.GetStringAsync("/api/v1/blocks"));

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        var item = Assert.Single(list.RootElement.GetProperty("data").EnumerateArray());
        Assert.Equal(other.Id, item.GetProperty("userId").GetString());
        Assert.Equal(other.Name, item.GetProperty("name").GetString());

        using var removed = await client.DeleteAsync($"/api/v1/blocks/{other.Id}");
        using var after = JsonDocument.Parse(await client.GetStringAsync("/api/v1/blocks"));
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Empty(after.RootElement.GetProperty("data").EnumerateArray());
    }

    [Fact]
    public async Task BlockingYourselfOrAMissingPersonFails()
    {
        var (client, user) = await NewUserAsync(UserRole.Client);

        using var self = await client.PostAsJsonAsync("/api/v1/blocks", new { userId = user.Id });
        using var missing = await client.PostAsJsonAsync("/api/v1/blocks", new { userId = Guid.NewGuid() });
        using var invalid = await client.PostAsJsonAsync("/api/v1/blocks", new { userId = "x" });

        await AssertFieldErrorAsync(self, "userId");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        await AssertFieldErrorAsync(invalid, "userId");
    }

    [Fact]
    public async Task ABlockInEitherDirectionStopsTheChat()
    {
        var (ownerClient, owner) = await NewUserAsync(UserRole.Owner);
        var (client, clientUser) = await NewUserAsync(UserRole.Client);
        var venueId = await PublishedVenueAsync(owner.Id);

        using var started = await client.PostAsJsonAsync("/api/v1/conversations", new { target = new { type = "venue", id = venueId }, text = "Hola" });
        Assert.Equal(HttpStatusCode.Created, started.StatusCode);
        using var startedJson = JsonDocument.Parse(await started.Content.ReadAsStringAsync());
        var conversationId = startedJson.RootElement.GetProperty("id").GetString();
        Assert.Equal(owner.Id, startedJson.RootElement.GetProperty("otherUserId").GetString());
        using (var ownerView = JsonDocument.Parse(await ownerClient.GetStringAsync($"/api/v1/conversations/{conversationId}")))
        {
            Assert.Equal(clientUser.Id, ownerView.RootElement.GetProperty("otherUserId").GetString());
        }

        // La dueña bloquea al cliente: ninguno de los dos puede escribir ni iniciar otra conversación.
        using var block = await ownerClient.PostAsJsonAsync("/api/v1/blocks", new { userId = clientUser.Id });
        using var clientSends = await client.PostAsJsonAsync($"/api/v1/conversations/{conversationId}/messages", new { text = "¿Sigue libre?" });
        using var ownerSends = await ownerClient.PostAsJsonAsync($"/api/v1/conversations/{conversationId}/messages", new { text = "Sí" });
        using var restart = await client.PostAsJsonAsync("/api/v1/conversations", new { target = new { type = "venue", id = venueId } });

        Assert.Equal(HttpStatusCode.Forbidden, clientSends.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, ownerSends.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, restart.StatusCode);
        using var problem = JsonDocument.Parse(await clientSends.Content.ReadAsStringAsync());
        Assert.Equal("No puedes enviar mensajes a esta persona.", problem.RootElement.GetProperty("title").GetString());

        using var unblock = await ownerClient.DeleteAsync($"/api/v1/blocks/{clientUser.Id}");
        using var again = await client.PostAsJsonAsync($"/api/v1/conversations/{conversationId}/messages", new { text = "¿Sigue libre?" });
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
    }

    [Fact]
    public async Task ProfileCanBeEditedPartially()
    {
        var (client, user) = await NewUserAsync(UserRole.Client);

        using var response = await client.PatchAsJsonAsync("/api/v1/users/me", new { name = "  Ana Pérez  " });
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Ana Pérez", json.RootElement.GetProperty("name").GetString());
        Assert.Equal(user.Phone, json.RootElement.GetProperty("phone").GetString());
        Assert.Equal(user.Email, json.RootElement.GetProperty("email").GetString());

        using var phone = await client.PatchAsJsonAsync("/api/v1/users/me", new { phone = "+524429876543" });
        using var me = JsonDocument.Parse(await client.GetStringAsync("/api/v1/users/me"));
        Assert.Equal(HttpStatusCode.OK, phone.StatusCode);
        Assert.Equal("Ana Pérez", me.RootElement.GetProperty("name").GetString());
        Assert.Equal("+524429876543", me.RootElement.GetProperty("phone").GetString());
    }

    [Theory]
    [InlineData("", null, "name")]
    [InlineData(null, "", "phone")]
    [InlineData(null, "12345678901234567", "phone")]
    public async Task InvalidProfileEditsAre400(string? name, string? phone, string field)
    {
        var (client, _) = await NewUserAsync(UserRole.Client);
        using var response = await client.PatchAsJsonAsync("/api/v1/users/me", new { name, phone });
        await AssertFieldErrorAsync(response, field);
    }

    [Fact]
    public async Task EditingTheProfileRequiresASession()
    {
        using var response = await factory.CreateClient().PatchAsJsonAsync("/api/v1/users/me", new { name = "Ana" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ChangingThePasswordClosesEverySessionAndTheNewOneWorks()
    {
        var (client, user) = await NewUserAsync(UserRole.Client);
        var refreshToken = await LoginRefreshTokenAsync(user.Email, Password);

        using var response = await client.PostAsJsonAsync("/api/v1/auth/password/change", new { currentPassword = Password, newPassword = "Otra-clave-segura-1" });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        using var refresh = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });
        using var oldLogin = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email = user.Email, password = Password });
        using var newLogin = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email = user.Email, password = "Otra-clave-segura-1" });
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
    }

    [Theory]
    [InlineData("Incorrecta-123", "Otra-clave-segura-1", "currentPassword")]
    [InlineData(Password, "corta", "newPassword")]
    [InlineData(Password, Password, "newPassword")]
    [InlineData("", "Otra-clave-segura-1", "currentPassword")]
    public async Task InvalidPasswordChangesAre400(string currentPassword, string newPassword, string field)
    {
        var (client, _) = await NewUserAsync(UserRole.Client);
        using var response = await client.PostAsJsonAsync("/api/v1/auth/password/change", new { currentPassword, newPassword });
        await AssertFieldErrorAsync(response, field);
    }

    [Fact]
    public async Task FiveWrongCurrentPasswordsLockTheChange()
    {
        var (client, _) = await NewUserAsync(UserRole.Client);
        HttpStatusCode last = default;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var response = await client.PostAsJsonAsync("/api/v1/auth/password/change", new { currentPassword = "Incorrecta-123", newPassword = "Otra-clave-segura-1" });
            last = response.StatusCode;
        }

        using var correct = await client.PostAsJsonAsync("/api/v1/auth/password/change", new { currentPassword = Password, newPassword = "Otra-clave-segura-1" });
        Assert.Equal(HttpStatusCode.TooManyRequests, last);
        Assert.Equal(HttpStatusCode.TooManyRequests, correct.StatusCode);
    }

    private async Task<string> LoginRefreshTokenAsync(string email, string password)
    {
        using var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("refreshToken").GetString()!;
    }

    private static async Task<string?> IdAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("id").GetString();
    }

    private static async Task AssertFieldErrorAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(json.RootElement.GetProperty("errors").TryGetProperty(field, out _), await response.Content.ReadAsStringAsync());
    }

    private async Task<string> PublishedVenueAsync(string ownerId)
    {
        using var scope = factory.Services.CreateScope();
        var venues = scope.ServiceProvider.GetRequiredService<IVenueRepository>();
        var venue = await venues.CreateAsync(new CreateVenueCommand(
            ownerId, "Salón Seguro", "Seguro", "Salón para probar bloqueos.", "Calle 3, Querétaro", "Centro",
            [-100.39, 20.59], 150, 30000m, "evento", 5, [], [new VenuePhotoCommand("https://example.test/p.jpg", 0)], Categories, []));
        await venues.PublishAsync(venue.Id, ownerId);
        return venue.Id;
    }

    private async Task<(HttpClient Client, User User)> NewUserAsync(UserRole role)
    {
        var email = $"safety-{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@virgo.mx";
        User user;
        using (var scope = factory.Services.CreateScope())
        {
            var clock = scope.ServiceProvider.GetRequiredService<IClock>();
            user = new User
            {
                Id = Guid.NewGuid().ToString("D"), Name = "Seguridad", Email = email, Phone = "+524421234567",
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
