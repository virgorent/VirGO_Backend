using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace VirGo.IntegrationTests;

public sealed class AuthTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task LoginThenLogoutInvalidatesOnlyThatSession()
    {
        using var client = factory.CreateClient();
        using var loginResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = "demo@virgo.mx", password = "VirGo-local-only-password" });
        var loginBody = await loginResponse.Content.ReadAsStringAsync();
        using var loginJson = JsonDocument.Parse(loginBody);
        var accessToken = loginJson.RootElement.GetProperty("accessToken").GetString();

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(accessToken));

        using var authorizedRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/_diagnostics/secure");
        authorizedRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var authorizedResponse = await client.SendAsync(authorizedRequest);
        Assert.Equal(HttpStatusCode.OK, authorizedResponse.StatusCode);

        using var logoutRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
        logoutRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var logoutResponse = await client.SendAsync(logoutRequest);
        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);

        using var rejectedRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/_diagnostics/secure");
        rejectedRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var rejectedResponse = await client.SendAsync(rejectedRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, rejectedResponse.StatusCode);
    }

    [Fact]
    public async Task UnknownEmailReturnsGenericUnauthorizedResponse()
    {
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = "unknown@virgo.mx", password = "wrong-password" });
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Correo o contraseña incorrectos", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LoginNormalizesEmailCaseAndWhitespace()
    {
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = "  DEMO@VIRGO.MX  ", password = "VirGo-local-only-password" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task LoginRejectsInvalidInputWithFieldErrors()
    {
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = "not-an-email", password = "" });
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("email", body, StringComparison.Ordinal);
        Assert.Contains("password", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PasswordForgotDoesNotRevealWhetherEmailExists()
    {
        using var client = factory.CreateClient();
        using var known = await client.PostAsJsonAsync("/api/v1/auth/password/forgot", new { email = "demo@virgo.mx" });
        using var unknown = await client.PostAsJsonAsync("/api/v1/auth/password/forgot", new { email = "missing@virgo.mx" });

        Assert.Equal(HttpStatusCode.Accepted, known.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, unknown.StatusCode);
        Assert.Equal(
            await known.Content.ReadAsStringAsync(),
            await unknown.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task EmailVerifyRequestDoesNotRevealWhetherEmailExists()
    {
        using var client = factory.CreateClient();
        using var known = await client.PostAsJsonAsync("/api/v1/auth/email/verify/request", new { email = "demo@virgo.mx" });
        using var unknown = await client.PostAsJsonAsync("/api/v1/auth/email/verify/request", new { email = "missing@virgo.mx" });
        using var invalid = await client.PostAsJsonAsync("/api/v1/auth/email/verify/request", new { email = "no-es-correo" });

        Assert.Equal(HttpStatusCode.NoContent, known.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task PasswordResetAndEmailVerifyRejectMalformedCodes()
    {
        using var client = factory.CreateClient();
        using var reset = await client.PostAsJsonAsync(
            "/api/v1/auth/password/reset",
            new { email = "demo@virgo.mx", code = "123", password = "New-password-123" });
        using var verify = await client.PostAsJsonAsync(
            "/api/v1/auth/email/verify",
            new { email = "demo@virgo.mx", code = "not-a-code" });

        Assert.Equal(HttpStatusCode.BadRequest, reset.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, verify.StatusCode);
    }

    [Fact]
    public async Task DeleteAccountRemovesUserAndRevokesAllSessions()
    {
        using var client = factory.CreateClient();
        var email = $"delete-{Guid.NewGuid():N}@virgo.test";
        const string password = "Password-Segura-1";

        using var register = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            name = "Cuenta por eliminar",
            email,
            password,
            phone = "+524421234567"
        });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);

        var firstToken = await LoginAsync(client, email, password);
        var secondToken = await LoginAsync(client, email, password);
        using var delete = new HttpRequestMessage(HttpMethod.Delete, "/api/v1/users/me");
        delete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", firstToken);

        using var deleteResponse = await client.SendAsync(delete);

        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(client, firstToken));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(client, secondToken));

        using var login = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email, password });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task PublicProfileReturnsOnlyPublicFieldsWithoutAuthentication()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(
            "/api/v1/users/8f6b8b48-f5d0-4f65-8fb0-2a7f0f6ab4b1/public");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = body.RootElement;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("8f6b8b48-f5d0-4f65-8fb0-2a7f0f6ab4b1", root.GetProperty("id").GetString());
        Assert.Equal("VirGo Demo", root.GetProperty("name").GetString());
        Assert.Equal("client", root.GetProperty("role").GetString());
        Assert.False(root.GetProperty("isVerified").GetBoolean());
        Assert.DoesNotContain("email", root.EnumerateObject().Select(property => property.Name), StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("phone", root.EnumerateObject().Select(property => property.Name), StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("passwordHash", root.EnumerateObject().Select(property => property.Name), StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PublicProfileReturnsNotFoundForUnknownUser()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(
            "/api/v1/users/11111111-1111-4111-8111-111111111111/public");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task PublicProfileTreatsInjectionPayloadAsAnUnknownId()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(
            "/api/v1/users/%24ne%3Anull/public");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task LogoutKeepsASecondSessionActive()
    {
        using var client = factory.CreateClient();
        var firstToken = await LoginAsync(client);
        var secondToken = await LoginAsync(client);

        using var logout = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
        logout.Headers.Authorization = new AuthenticationHeaderValue("Bearer", firstToken);
        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(logout)).StatusCode);

        using var secondRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/_diagnostics/secure");
        secondRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secondToken);
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(secondRequest)).StatusCode);
    }

    private static async Task<string> LoginAsync(HttpClient client)
    {
        return await LoginAsync(client, "demo@virgo.mx", "VirGo-local-only-password");
    }

    private static async Task<string> LoginAsync(HttpClient client, string email, string password)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email, password });
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("accessToken").GetString()!;
    }

    private static async Task<HttpStatusCode> StatusAsync(HttpClient client, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/_diagnostics/secure");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }
}
