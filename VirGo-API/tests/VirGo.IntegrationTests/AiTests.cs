using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VirGo.Application.Ai;
using Xunit;

namespace VirGo.IntegrationTests;

// Spec 906: contrato HTTP de la IA con un generador simulado (sin llamar a Gemini).
public sealed class AiTests(AiTests.AiFactory factory) : IClassFixture<AiTests.AiFactory>
{
    private const string DemoEventId = "eeeeeeee-eeee-4eee-8eee-eeeeeeeeeeee";

    [Fact]
    public async Task IdeasReturnTheAppContract()
    {
        using var client = await LoginAsync("demo@virgo.mx");

        using var response = await client.PostAsJsonAsync("/api/v1/ai/ideas", new { eventType = "Boda", guests = 120, budget = 150000 });
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var first = body.RootElement.GetProperty("data")[0];
        Assert.Equal("Arco floral", first.GetProperty("title").GetString());
        Assert.Equal(12000m, first.GetProperty("cost").GetDecimal());
    }

    [Fact]
    public async Task AssistantReturns201WithReply()
    {
        using var client = await LoginAsync("demo@virgo.mx");

        using var response = await client.PostAsJsonAsync("/api/v1/assistant/messages", new
        {
            message = "¿Cuántos meseros necesito?",
            eventId = DemoEventId,
            history = new[] { new { role = "user", text = "Hola" }, new { role = "assistant", text = "¿En qué te ayudo?" } }
        });
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Unos 8 meseros.", body.RootElement.GetProperty("reply").GetString());
        Assert.False(body.RootElement.GetProperty("uncertain").GetBoolean());
        Assert.True(Guid.TryParse(body.RootElement.GetProperty("id").GetString(), out _));
    }

    [Fact]
    public async Task AssistantValidatesByField()
    {
        using var client = await LoginAsync("demo@virgo.mx");

        using var response = await client.PostAsJsonAsync("/api/v1/assistant/messages", new { message = new string('a', 501), eventId = "no-uuid" });
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty("message", out _));
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty("eventId", out _));
    }

    [Fact]
    public async Task AnonymousCallersAreRejected()
    {
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/ai/ideas", new { guests = 10 });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task DisabledAssistantAnswers503()
    {
        await using var disabled = new ApiFactory();
        using var client = disabled.CreateClient();
        await AuthorizeAsync(client, "demo@virgo.mx");

        using var response = await client.PostAsJsonAsync("/api/v1/ai/ideas", new { guests = 10 });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    private async Task<HttpClient> LoginAsync(string email)
    {
        var client = factory.CreateClient();
        await AuthorizeAsync(client, email);
        return client;
    }

    private static async Task AuthorizeAsync(HttpClient client, string email)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "VirGo-local-only-password" });
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", json.RootElement.GetProperty("accessToken").GetString());
    }

    public sealed class AiFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("RateLimiting:PermitLimit", "1000");
            builder.UseSetting("Jwt:SigningKey", "TestingOnlySigningKeyMustBeAtLeast32Characters");
            builder.UseSetting("Assistant:Enabled", "true");
            builder.ConfigureTestServices(services => services.Replace(ServiceDescriptor.Singleton<IAiTextGenerator, ScriptedGenerator>()));
        }
    }

    private sealed class ScriptedGenerator : IAiTextGenerator
    {
        public Task<AiResult> GenerateAsync(AiRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new AiResult(AiStatus.Ok, request.ResponseSchemaJson.Contains("ideas", StringComparison.Ordinal)
                ? """{"ideas":[{"title":"Arco floral","description":"Flores blancas en la entrada.","cost":12000}]}"""
                : """{"reply":"Unos 8 meseros.","uncertain":false}"""));
    }
}
