using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using VirGo.Infrastructure.Contact;
using Xunit;

namespace VirGo.IntegrationTests;

// Spec 096: formulario de contacto con o sin sesión.
public sealed class ContactTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task AnonymousMessageIsSaved()
    {
        using var client = factory.CreateClient();
        var email = $"ayuda-{Guid.NewGuid():N}@virgo.test";

        using var response = await client.PostAsJsonAsync("/api/v1/contact", new { name = "Ana", email, message = "No puedo subir fotos de mi salón." });
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(Guid.TryParse(body.RootElement.GetProperty("id").GetString(), out _));
        var saved = Assert.Single(factory.Services.GetRequiredService<InMemoryContactRepository>().Messages, item => item.Email == email);
        Assert.Null(saved.UserId);
    }

    [Fact]
    public async Task MessageWithSessionIsLinkedToTheUser()
    {
        using var client = factory.CreateClient();
        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "demo@virgo.mx", password = "VirGo-local-only-password" });
        using var token = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.RootElement.GetProperty("accessToken").GetString());
        var email = $"ayuda-{Guid.NewGuid():N}@virgo.test";

        using var response = await client.PostAsJsonAsync("/api/v1/contact", new { name = "Demo", email, message = "Quiero cambiar la fecha de mi evento." });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var saved = Assert.Single(factory.Services.GetRequiredService<InMemoryContactRepository>().Messages, item => item.Email == email);
        Assert.Equal("8f6b8b48-f5d0-4f65-8fb0-2a7f0f6ab4b1", saved.UserId);
    }

    [Theory]
    [InlineData("", "a@b.co", "Mensaje suficientemente largo", "name")]
    [InlineData("Ana", "no-es-correo", "Mensaje suficientemente largo", "email")]
    [InlineData("Ana", "a@b.co", "corto", "message")]
    [InlineData("Ana", "a@b.co", null, "message")]
    public async Task InvalidFieldsAre400(string? name, string? email, string? message, string field)
    {
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/contact", new { name, email, message });
        await AssertFieldAsync(response, field);
    }

    [Fact]
    public async Task VeryLongMessageIs400NotServerError()
    {
        using var client = factory.CreateClient();
        using var exact = await client.PostAsJsonAsync("/api/v1/contact", new { name = "Ana", email = $"a-{Guid.NewGuid():N}@b.co", message = new string('a', 1000) });
        using var tooLong = await client.PostAsJsonAsync("/api/v1/contact", new { name = "Ana", email = "a@b.co", message = new string('a', 1500) });

        Assert.Equal(HttpStatusCode.Created, exact.StatusCode);
        await AssertFieldAsync(tooLong, "message");
    }

    [Fact]
    public async Task RepeatedMessagesFromTheSameEmailAre429()
    {
        // Fábrica propia: el límite por IP no debe afectar a las demás pruebas.
        await using var isolated = new ApiFactory();
        using var client = isolated.CreateClient();
        var email = $"insistente-{Guid.NewGuid():N}@virgo.test";
        var codes = new List<HttpStatusCode>();
        for (var attempt = 0; attempt < 4; attempt++)
        {
            using var response = await client.PostAsJsonAsync("/api/v1/contact", new { name = "Luis", email, message = "Necesito ayuda con mi reserva." });
            codes.Add(response.StatusCode);
        }

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Created, HttpStatusCode.Created, HttpStatusCode.TooManyRequests], codes);
    }

    private static async Task AssertFieldAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty(field, out _), field);
    }
}
