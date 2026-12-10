using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using VirGo.Application.Email;
using VirGo.Infrastructure.Jobs;

namespace VirGo.IntegrationTests;

/// <summary>Spec 113: verificación en dos pasos por correo, de punta a punta.</summary>
public sealed class MfaTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "Password-Segura-1";

    [Fact]
    public async Task LoginWithoutMfaKeepsTheUsualResponse()
    {
        using var client = factory.CreateClient();
        var email = await RegisterAsync(client);

        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password });
        using var body = await JsonAsync(login);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.False(body.RootElement.GetProperty("mfaRequired").GetBoolean());
        Assert.True(body.RootElement.TryGetProperty("accessToken", out _));
        Assert.True(body.RootElement.TryGetProperty("refreshToken", out _));
    }

    [Fact]
    public async Task EnableThenLoginRequiresTheEmailedCode()
    {
        using var client = factory.CreateClient();
        var email = await RegisterAsync(client);
        var access = await EnableMfaAsync(client, email);

        using (var me = await SendAsync(client, HttpMethod.Get, "/api/v1/users/me", access))
        using (var meBody = await JsonAsync(me))
        {
            Assert.True(meBody.RootElement.GetProperty("mfaEnabled").GetBoolean());
        }

        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password });
        using var challenge = await JsonAsync(login);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.True(challenge.RootElement.GetProperty("mfaRequired").GetBoolean());
        Assert.Equal(600, challenge.RootElement.GetProperty("expiresInSeconds").GetInt32());
        Assert.False(challenge.RootElement.TryGetProperty("accessToken", out _));
        Assert.False(challenge.RootElement.TryGetProperty("refreshToken", out _));
        var mfaToken = challenge.RootElement.GetProperty("mfaToken").GetString()!;
        var code = LastCode(email);

        using var wrong = await client.PostAsJsonAsync("/api/v1/auth/mfa/verify", new { mfaToken, code = Other(code) });
        using (var wrongBody = await JsonAsync(wrong))
        {
            Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
            Assert.Equal("El código no es válido.", wrongBody.RootElement.GetProperty("errors").GetProperty("code")[0].GetString());
        }

        using var verify = await client.PostAsJsonAsync("/api/v1/auth/mfa/verify", new { mfaToken, code });
        using var tokens = await JsonAsync(verify);
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        Assert.False(tokens.RootElement.GetProperty("mfaRequired").GetBoolean());
        foreach (var field in new[] { "accessToken", "tokenType", "expiresIn", "refreshToken", "refreshTokenExpiresAt", "user" })
        {
            Assert.True(tokens.RootElement.TryGetProperty(field, out _), field);
        }

        using var reuse = await client.PostAsJsonAsync("/api/v1/auth/mfa/verify", new { mfaToken, code });
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
    }

    [Fact]
    public async Task FiveWrongCodesInvalidateTheChallenge()
    {
        using var client = factory.CreateClient();
        var email = await RegisterAsync(client);
        await EnableMfaAsync(client, email);
        var mfaToken = await StartLoginAsync(client, email);
        var code = LastCode(email);

        for (var attempt = 1; attempt < 5; attempt++)
        {
            using var wrong = await client.PostAsJsonAsync("/api/v1/auth/mfa/verify", new { mfaToken, code = Other(code) });
            Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        }

        using var fifth = await client.PostAsJsonAsync("/api/v1/auth/mfa/verify", new { mfaToken, code = Other(code) });
        using (var problem = await JsonAsync(fifth))
        {
            Assert.Equal(HttpStatusCode.TooManyRequests, fifth.StatusCode);
            Assert.Equal("Demasiados intentos. Inicia sesión de nuevo.", problem.RootElement.GetProperty("title").GetString());
        }

        using var after = await client.PostAsJsonAsync("/api/v1/auth/mfa/verify", new { mfaToken, code });
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
    }

    [Fact]
    public async Task UnknownTokenAndMalformedRequestsAreRejected()
    {
        using var client = factory.CreateClient();

        using var unknown = await client.PostAsJsonAsync("/api/v1/auth/mfa/verify", new { mfaToken = "no-existe", code = "123456" });
        using var malformed = await client.PostAsJsonAsync("/api/v1/auth/mfa/verify", new { mfaToken = "", code = "12ab" });
        using var resendUnknown = await client.PostAsJsonAsync("/api/v1/auth/mfa/resend", new { mfaToken = "no-existe" });

        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        using var body = await JsonAsync(malformed);
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty("code", out _));
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty("mfaToken", out _));
        Assert.Equal(HttpStatusCode.Unauthorized, resendUnknown.StatusCode);
    }

    [Fact]
    public async Task ResendRightAwayIsThrottled()
    {
        using var client = factory.CreateClient();
        var email = await RegisterAsync(client);
        await EnableMfaAsync(client, email);
        var mfaToken = await StartLoginAsync(client, email);

        using var resend = await client.PostAsJsonAsync("/api/v1/auth/mfa/resend", new { mfaToken });

        Assert.Equal(HttpStatusCode.TooManyRequests, resend.StatusCode);
        Assert.Equal("60", resend.Headers.RetryAfter?.Delta?.TotalSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task DisableNeedsThePasswordAndRestoresNormalLogin()
    {
        using var client = factory.CreateClient();
        var email = await RegisterAsync(client);
        var access = await EnableMfaAsync(client, email);

        using var wrong = await SendAsync(client, HttpMethod.Post, "/api/v1/users/me/mfa/disable", access, new { password = "Incorrecta-123" });
        using (var wrongBody = await JsonAsync(wrong))
        {
            Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
            Assert.True(wrongBody.RootElement.GetProperty("errors").TryGetProperty("password", out _));
        }

        using var disable = await SendAsync(client, HttpMethod.Post, "/api/v1/users/me/mfa/disable", access, new { password = Password });
        Assert.Equal(HttpStatusCode.NoContent, disable.StatusCode);

        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password });
        using var body = await JsonAsync(login);
        Assert.False(body.RootElement.GetProperty("mfaRequired").GetBoolean());
        Assert.True(body.RootElement.TryGetProperty("accessToken", out _));
    }

    [Fact]
    public async Task MfaSettingsRequireAuthentication()
    {
        using var client = factory.CreateClient();

        using var enable = await client.PostAsync("/api/v1/users/me/mfa/enable", null);
        using var confirm = await client.PostAsJsonAsync("/api/v1/users/me/mfa/confirm", new { code = "123456" });
        using var disable = await client.PostAsJsonAsync("/api/v1/users/me/mfa/disable", new { password = Password });

        Assert.Equal(HttpStatusCode.Unauthorized, enable.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, confirm.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, disable.StatusCode);
    }

    [Fact]
    public async Task ConfirmRejectsAWrongCode()
    {
        using var client = factory.CreateClient();
        var email = await RegisterAsync(client);
        var access = await LoginAsync(client, email);
        using var enable = await SendAsync(client, HttpMethod.Post, "/api/v1/users/me/mfa/enable", access);
        Assert.Equal(HttpStatusCode.Accepted, enable.StatusCode);

        using var confirm = await SendAsync(client, HttpMethod.Post, "/api/v1/users/me/mfa/confirm", access, new { code = Other(LastCode(email)) });
        using var body = await JsonAsync(confirm);

        Assert.Equal(HttpStatusCode.BadRequest, confirm.StatusCode);
        Assert.Equal("El código no es válido.", body.RootElement.GetProperty("errors").GetProperty("code")[0].GetString());
    }

    private static async Task<string> RegisterAsync(HttpClient client)
    {
        var email = $"mfa-{Guid.NewGuid():N}@virgo.test";
        using var register = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            name = "Cuenta con MFA",
            email,
            password = Password,
            phone = "+524421234567"
        });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        return email;
    }

    private static async Task<string> LoginAsync(HttpClient client, string email)
    {
        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password });
        using var body = await JsonAsync(login);
        return body.RootElement.GetProperty("accessToken").GetString()!;
    }

    private async Task<string> EnableMfaAsync(HttpClient client, string email)
    {
        var access = await LoginAsync(client, email);
        using var enable = await SendAsync(client, HttpMethod.Post, "/api/v1/users/me/mfa/enable", access);
        Assert.Equal(HttpStatusCode.Accepted, enable.StatusCode);
        using var confirm = await SendAsync(client, HttpMethod.Post, "/api/v1/users/me/mfa/confirm", access, new { code = LastCode(email) });
        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);
        return access;
    }

    private static async Task<string> StartLoginAsync(HttpClient client, string email)
    {
        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password });
        using var body = await JsonAsync(login);
        return body.RootElement.GetProperty("mfaToken").GetString()!;
    }

    private string LastCode(string email) => factory.Services.GetRequiredService<InMemoryJobPublisher>().Messages
        .Last(message => message.Data is not null
            && message.Data.TryGetValue("template", out var template) && template == EmailTemplates.MfaCode
            && message.Data.TryGetValue("to", out var to) && to == email)
        .Data!["code"];

    private static string Other(string code) => code == "000000" ? "111111" : "000000";

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string access, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }

    private static async Task<JsonDocument> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync());
}
