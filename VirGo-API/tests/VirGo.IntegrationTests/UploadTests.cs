using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Domain.Auth;
using VirGo.Infrastructure.Media;
using Xunit;

namespace VirGo.IntegrationTests;

// Spec 904/907: contrato HTTP de la subida de fotos y su moderación (almacenamiento en memoria).
public sealed class UploadTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData(UserRole.Owner, "venue_photo")]
    [InlineData(UserRole.Provider, "provider_photo")]
    public async Task OwnersAndProvidersGetAPresignedUrl(UserRole role, string purpose)
    {
        using var client = await NewClientAsync(role);

        using var response = await client.PostAsJsonAsync("/api/v1/uploads", new { purpose, contentType = "image/jpeg", size = 120_000 });
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = body.RootElement;

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.StartsWith("https://", root.GetProperty("uploadUrl").GetString(), StringComparison.Ordinal);
        Assert.StartsWith("https://", root.GetProperty("url").GetString(), StringComparison.Ordinal);
        Assert.StartsWith("pending/", root.GetProperty("key").GetString(), StringComparison.Ordinal);
        Assert.Equal("PUT", root.GetProperty("method").GetString());
        Assert.Equal("image/jpeg", root.GetProperty("headers").GetProperty("Content-Type").GetString());
        Assert.True(root.TryGetProperty("expiresAt", out _));
    }

    [Fact]
    public async Task FullFlowConfirmsARealJpeg()
    {
        using var client = await NewClientAsync(UserRole.Owner);
        using var created = await client.PostAsJsonAsync("/api/v1/uploads", new { purpose = "venue_photo", contentType = "image/jpeg", size = 10 });
        using var ticket = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var key = ticket.RootElement.GetProperty("key").GetString()!;
        factory.Services.GetRequiredService<InMemoryMediaStorage>().Put(key, [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10]);

        using var confirm = await client.PostAsJsonAsync("/api/v1/uploads/confirm", new { key });
        using var body = JsonDocument.Parse(await confirm.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        Assert.Equal(ticket.RootElement.GetProperty("url").GetString(), body.RootElement.GetProperty("url").GetString());
        // Lo validado pasa de pending/ a uploads/; lo pendiente ya no existe.
        var storage = factory.Services.GetRequiredService<InMemoryMediaStorage>();
        Assert.False(storage.Contains(key));
        Assert.True(storage.Contains("uploads/" + key["pending/".Length..]));
        Assert.Contains("/uploads/", body.RootElement.GetProperty("url").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConfirmRejectsAFileThatIsNotAnImage()
    {
        using var client = await NewClientAsync(UserRole.Owner);
        using var created = await client.PostAsJsonAsync("/api/v1/uploads", new { purpose = "venue_photo", contentType = "image/png", size = 10 });
        using var ticket = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var key = ticket.RootElement.GetProperty("key").GetString()!;
        var storage = factory.Services.GetRequiredService<InMemoryMediaStorage>();
        storage.Put(key, "<script>alert(1)</script>"u8.ToArray());

        using var confirm = await client.PostAsJsonAsync("/api/v1/uploads/confirm", new { key });

        await AssertFieldErrorsAsync(confirm, "file");
        Assert.False(storage.Contains(key));
    }

    [Fact]
    public async Task ConfirmRejectsAndDeletesAPhotoBlockedByModeration()
    {
        using var client = await NewClientAsync(UserRole.Owner);
        var key = await CreatePendingJpegAsync(client);
        factory.Services.GetRequiredService<InMemoryImageModerator>().Block(key, "Explicit");

        using var confirm = await client.PostAsJsonAsync("/api/v1/uploads/confirm", new { key });
        var text = await confirm.Content.ReadAsStringAsync();

        await AssertFieldErrorsAsync(confirm, "file");
        Assert.Contains("no está permitida", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Explicit", text, StringComparison.Ordinal);
        var storage = factory.Services.GetRequiredService<InMemoryMediaStorage>();
        Assert.False(storage.Contains(key));
        Assert.False(storage.Contains("uploads/" + key["pending/".Length..]));
    }

    [Fact]
    public async Task ConfirmIs503AndDoesNotPublishWhenModerationIsUnavailable()
    {
        using var client = await NewClientAsync(UserRole.Owner);
        var key = await CreatePendingJpegAsync(client);
        factory.Services.GetRequiredService<InMemoryImageModerator>().FailOn(key);

        using var confirm = await client.PostAsJsonAsync("/api/v1/uploads/confirm", new { key });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, confirm.StatusCode);
        Assert.Contains("No pudimos revisar la foto", await confirm.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        var storage = factory.Services.GetRequiredService<InMemoryMediaStorage>();
        Assert.True(storage.Contains(key));
        Assert.False(storage.Contains("uploads/" + key["pending/".Length..]));
    }

    private async Task<string> CreatePendingJpegAsync(HttpClient client)
    {
        using var created = await client.PostAsJsonAsync("/api/v1/uploads", new { purpose = "venue_photo", contentType = "image/jpeg", size = 10 });
        using var ticket = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var key = ticket.RootElement.GetProperty("key").GetString()!;
        factory.Services.GetRequiredService<InMemoryMediaStorage>().Put(key, [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10]);
        return key;
    }

    [Fact]
    public async Task ConfirmOfAMissingFileIs404()
    {
        using var client = await NewClientAsync(UserRole.Owner);
        using var created = await client.PostAsJsonAsync("/api/v1/uploads", new { purpose = "floor_plan", contentType = "image/png", size = 10 });
        using var ticket = JsonDocument.Parse(await created.Content.ReadAsStringAsync());

        using var confirm = await client.PostAsJsonAsync("/api/v1/uploads/confirm", new { key = ticket.RootElement.GetProperty("key").GetString() });

        Assert.Equal(HttpStatusCode.NotFound, confirm.StatusCode);
    }

    [Fact]
    public async Task InvalidRequestsAreRejectedByField()
    {
        using var client = await NewClientAsync(UserRole.Owner);

        using var response = await client.PostAsJsonAsync("/api/v1/uploads", new { purpose = "avatar", contentType = "image/gif", size = 6_000_000 });

        await AssertFieldErrorsAsync(response, "purpose", "contentType", "size");
    }

    [Fact]
    public async Task ClientsCannotUpload()
    {
        using var client = await NewClientAsync(UserRole.Client);
        using var response = await client.PostAsJsonAsync("/api/v1/uploads", new { purpose = "venue_photo", contentType = "image/jpeg", size = 10 });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AnonymousCallersAreRejected()
    {
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/uploads", new { purpose = "venue_photo", contentType = "image/jpeg", size = 10 });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static async Task AssertFieldErrorsAsync(HttpResponseMessage response, params string[] fields)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = body.RootElement.GetProperty("errors");
        foreach (var field in fields) Assert.True(errors.TryGetProperty(field, out _), field);
    }

    private async Task<HttpClient> NewClientAsync(UserRole role)
    {
        var email = $"uploads-{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@virgo.mx";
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
        }

        var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "Strong-password-123" });
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", json.RootElement.GetProperty("accessToken").GetString());
        return client;
    }
}
