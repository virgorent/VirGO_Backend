using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Application.Jobs;
using VirGo.Domain.Auth;
using VirGo.Infrastructure.Jobs;
using Xunit;

namespace VirGo.IntegrationTests;

// Chat entre cliente y dueño de salón (specs 084–089).
public sealed class ConversationsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string SeedVenueId = "11111111-1111-4111-8111-111111111111";
    private const string SeedOwnerId = "22222222-2222-4222-8222-222222222222";
    private const string Password = "Strong-password-123";
    private static readonly SemaphoreSlim OwnerGate = new(1, 1);

    [Fact]
    public async Task ClientAndOwnerExchangeMessages()
    {
        using var client = await NewClientAsync(UserRole.Client);
        using var owner = await SeedOwnerAsync();

        using var start = await client.PostAsJsonAsync("/api/v1/conversations", new { target = new { type = "venue", id = SeedVenueId }, text = "Hola, ¿tienen libre el 10 de octubre?" });
        using var started = await JsonAsync(start);
        var conversationId = started.RootElement.GetProperty("id").GetString();
        Assert.Equal(HttpStatusCode.Created, start.StatusCode);
        Assert.Equal("VirGo Demo Venue", started.RootElement.GetProperty("target").GetProperty("name").GetString());
        Assert.Equal("Hola, ¿tienen libre el 10 de octubre?", started.RootElement.GetProperty("lastMessage").GetString());

        using var inbox = await JsonAsync(await owner.GetAsync("/api/v1/conversations"));
        var item = Assert.Single(inbox.RootElement.GetProperty("data").EnumerateArray(), entry => entry.GetProperty("id").GetString() == conversationId);
        Assert.Equal(1, item.GetProperty("unread").GetInt32());
        Assert.Equal("Client", item.GetProperty("clientName").GetString());

        using var reply = await owner.PostAsJsonAsync($"/api/v1/conversations/{conversationId}/messages", new { text = "Sí, con gusto." });
        using var replyBody = await JsonAsync(reply);
        Assert.Equal(HttpStatusCode.Created, reply.StatusCode);
        Assert.True(replyBody.RootElement.GetProperty("mine").GetBoolean());

        using var thread = await JsonAsync(await client.GetAsync($"/api/v1/conversations/{conversationId}/messages"));
        var messages = thread.RootElement.GetProperty("data").EnumerateArray().ToArray();
        Assert.Equal(2, messages.Length);
        Assert.True(messages[0].GetProperty("mine").GetBoolean());
        Assert.False(messages[1].GetProperty("mine").GetBoolean());
        Assert.Equal("Sí, con gusto.", messages[1].GetProperty("text").GetString());

        using var read = await client.PatchAsync($"/api/v1/conversations/{conversationId}/read", null);
        using var detail = await JsonAsync(await client.GetAsync($"/api/v1/conversations/{conversationId}"));
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(0, detail.RootElement.GetProperty("unread").GetInt32());

        var notices = (InMemoryNoticeRepository)factory.Services.GetRequiredService<INoticeRepository>();
        Assert.Contains(notices.Notices, notice => notice.UserId == SeedOwnerId && notice.Kind == "message" && notice.Link == $"/conversations/{conversationId}");
    }

    [Fact]
    public async Task StartingTwiceReturnsTheSameConversation()
    {
        using var client = await NewClientAsync(UserRole.Client);

        using var first = await client.PostAsJsonAsync("/api/v1/conversations", new { target = new { type = "venue", id = SeedVenueId }, text = "Hola" });
        using var second = await client.PostAsJsonAsync("/api/v1/conversations", new { target = new { type = "venue", id = SeedVenueId }, text = "¿Sigue disponible?" });
        using var firstBody = await JsonAsync(first);
        using var secondBody = await JsonAsync(second);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(firstBody.RootElement.GetProperty("id").GetString(), secondBody.RootElement.GetProperty("id").GetString());
        Assert.Equal("¿Sigue disponible?", secondBody.RootElement.GetProperty("lastMessage").GetString());
    }

    [Fact]
    public async Task OutsidersGet404()
    {
        using var client = await NewClientAsync(UserRole.Client);
        using var outsider = await NewClientAsync(UserRole.Client);
        using var start = await JsonAsync(await client.PostAsJsonAsync("/api/v1/conversations", new { target = new { type = "venue", id = SeedVenueId }, text = "Hola" }));
        var id = start.RootElement.GetProperty("id").GetString();

        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/v1/conversations/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/v1/conversations/{id}/messages")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.PostAsJsonAsync($"/api/v1/conversations/{id}/messages", new { text = "intruso" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.PatchAsync($"/api/v1/conversations/{id}/read", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync("/api/v1/conversations/no-es-uuid")).StatusCode);
        using var inbox = await JsonAsync(await outsider.GetAsync("/api/v1/conversations"));
        Assert.DoesNotContain(inbox.RootElement.GetProperty("data").EnumerateArray(), entry => entry.GetProperty("id").GetString() == id);
    }

    [Theory]
    [InlineData("venue", "00000000-0000-4000-8000-000000000000", "Hola", "target.id")]
    [InlineData("salon", SeedVenueId, "Hola", "target.type")]
    [InlineData("venue", "no-uuid", "Hola", "target.id")]
    [InlineData("venue", SeedVenueId, "", "text")]
    public async Task StartValidatesByField(string type, string id, string text, string field)
    {
        using var client = await NewClientAsync(UserRole.Client);
        using var response = await client.PostAsJsonAsync("/api/v1/conversations", new { target = new { type, id }, text });
        await AssertFieldErrorAsync(response, field);
    }

    [Theory]
    [InlineData(1001)]
    [InlineData(1500)]
    public async Task LongMessagesAre400(int length)
    {
        using var client = await NewClientAsync(UserRole.Client);
        using var start = await JsonAsync(await client.PostAsJsonAsync("/api/v1/conversations", new { target = new { type = "venue", id = SeedVenueId }, text = "Hola" }));
        var id = start.RootElement.GetProperty("id").GetString();

        using var response = await client.PostAsJsonAsync($"/api/v1/conversations/{id}/messages", new { text = new string('a', length) });

        await AssertFieldErrorAsync(response, "text");
    }

    [Fact]
    public async Task ExactLimitIsAccepted()
    {
        using var client = await NewClientAsync(UserRole.Client);
        using var start = await JsonAsync(await client.PostAsJsonAsync("/api/v1/conversations", new { target = new { type = "venue", id = SeedVenueId }, text = "Hola" }));
        var id = start.RootElement.GetProperty("id").GetString();

        using var response = await client.PostAsJsonAsync($"/api/v1/conversations/{id}/messages", new { text = new string('a', 1000) });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task OnlyClientsStartConversationsAndAnonymousGets401()
    {
        using var owner = await NewClientAsync(UserRole.Owner);
        using var anonymous = factory.CreateClient();

        using var byOwner = await owner.PostAsJsonAsync("/api/v1/conversations", new { target = new { type = "venue", id = SeedVenueId }, text = "Hola" });
        using var list = await anonymous.GetAsync("/api/v1/conversations");

        Assert.Equal(HttpStatusCode.Forbidden, byOwner.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
    }

    private static async Task<JsonDocument> JsonAsync(HttpResponseMessage response) => JsonDocument.Parse(await response.Content.ReadAsStringAsync());

    private static async Task AssertFieldErrorAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = await JsonAsync(response);
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty(field, out _), field);
    }

    // El salón de ejemplo pertenece a este dueño; se crea una sola vez por fábrica.
    private async Task<HttpClient> SeedOwnerAsync()
    {
        const string email = "dueno-demo-chat@virgo.mx";
        await OwnerGate.WaitAsync();
        try
        {
            using var scope = factory.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
            if (await users.FindByIdAsync(SeedOwnerId) is null)
            {
                var clock = scope.ServiceProvider.GetRequiredService<IClock>();
                var owner = new User
                {
                    Id = SeedOwnerId, Name = "Dueño Demo", Email = email, Phone = "+524420000001", PasswordHash = string.Empty,
                    Role = UserRole.Owner, CreatedAt = clock.UtcNow, UpdatedAt = clock.UtcNow
                };
                owner.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Hash(owner, Password);
                await users.AddAsync(owner);
            }
        }
        finally
        {
            OwnerGate.Release();
        }

        return await LoginAsync(email);
    }

    private async Task<HttpClient> NewClientAsync(UserRole role)
    {
        var email = $"chat-{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@virgo.mx";
        using (var scope = factory.Services.CreateScope())
        {
            var clock = scope.ServiceProvider.GetRequiredService<IClock>();
            var user = new User
            {
                Id = Guid.NewGuid().ToString("D"), Name = role.ToString(), Email = email, Phone = "+525500000000", PasswordHash = string.Empty,
                Role = role, CreatedAt = clock.UtcNow, UpdatedAt = clock.UtcNow
            };
            user.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Hash(user, Password);
            await scope.ServiceProvider.GetRequiredService<IUserRepository>().AddAsync(user);
        }

        return await LoginAsync(email);
    }

    private async Task<HttpClient> LoginAsync(string email)
    {
        var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password });
        using var json = await JsonAsync(response);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", json.RootElement.GetProperty("accessToken").GetString());
        return client;
    }
}
