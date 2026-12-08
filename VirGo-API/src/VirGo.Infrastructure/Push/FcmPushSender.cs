using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using VirGo.Application.Abstractions;
using VirGo.Application.Push;

namespace VirGo.Infrastructure.Push;

/// <summary>Datos de la cuenta de servicio de Firebase (JSON de SSM <c>/virgo/prod/Firebase/ServiceAccountJson</c>).</summary>
public sealed record FirebaseServiceAccount(string ProjectId, string ClientEmail, string PrivateKeyPem, Uri TokenUri)
{
    public static FirebaseServiceAccount? TryParse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            string? Read(string name) => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
            var projectId = Read("project_id");
            var email = Read("client_email");
            var key = Read("private_key");
            if (string.IsNullOrWhiteSpace(projectId) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(key)) return null;
            return new FirebaseServiceAccount(projectId, email, key, new Uri(Read("token_uri") ?? "https://oauth2.googleapis.com/token"));
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>
/// FCM HTTP v1 (spec 105, RF-10) sin SDK de Google: firma un JWT RS256 con la cuenta de servicio, lo cambia por un
/// token de acceso (se guarda en memoria ~50 min) y envía el mensaje. Nunca registra tokens ni la llave.
/// </summary>
public sealed partial class FcmPushSender(HttpClient http, FirebaseServiceAccount account, IClock clock, ILogger<FcmPushSender> logger) : IPushSender, IDisposable
{
    public const string AndroidChannelId = "virgo_avisos";
    private const string Scope = "https://www.googleapis.com/auth/firebase.messaging";
    private readonly SemaphoreSlim tokenGate = new(1, 1);
    private string? accessToken;
    private DateTime accessTokenExpiresAt;

    public async Task<PushResult> SendAsync(string token, PushMessage message, CancellationToken cancellationToken = default)
    {
        var bearer = await AccessTokenAsync(cancellationToken);
        if (bearer is null) return PushResult.Failed;

        var body = new JsonObject
        {
            ["message"] = new JsonObject
            {
                ["token"] = token,
                ["notification"] = new JsonObject { ["title"] = message.Title, ["body"] = message.Body },
                ["data"] = new JsonObject { ["type"] = message.Type, ["id"] = message.Id },
                ["android"] = new JsonObject
                {
                    ["priority"] = "high",
                    ["notification"] = new JsonObject { ["channel_id"] = AndroidChannelId }
                }
            }
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"https://fcm.googleapis.com/v1/projects/{Uri.EscapeDataString(account.ProjectId)}/messages:send"))
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", bearer);

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode) return PushResult.Sent;

            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound || text.Contains("UNREGISTERED", StringComparison.Ordinal)
                || (response.StatusCode == HttpStatusCode.BadRequest && text.Contains("INVALID_ARGUMENT", StringComparison.Ordinal)))
            {
                return PushResult.InvalidToken;
            }

            if (response.StatusCode == HttpStatusCode.Unauthorized) accessToken = null;
            LogFcmStatus(logger, (int)response.StatusCode);
            return PushResult.Failed;
        }
        catch (HttpRequestException exception)
        {
            LogFcmError(logger, exception.GetType().Name);
            return PushResult.Failed;
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogFcmError(logger, exception.GetType().Name);
            return PushResult.Failed;
        }
    }

    private async Task<string?> AccessTokenAsync(CancellationToken cancellationToken)
    {
        await tokenGate.WaitAsync(cancellationToken);
        try
        {
            if (accessToken is not null && clock.UtcNow < accessTokenExpiresAt) return accessToken;

            using var request = new HttpRequestMessage(HttpMethod.Post, account.TokenUri)
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                    ["assertion"] = SignedAssertion(account, clock.UtcNow)
                })
            };
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                LogTokenStatus(logger, (int)response.StatusCode);
                return null;
            }

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            accessToken = document.RootElement.GetProperty("access_token").GetString();
            var lifetime = document.RootElement.TryGetProperty("expires_in", out var expires) && expires.TryGetInt32(out var seconds) ? seconds : 3600;
            // Se renueva 10 minutos antes de que venza.
            accessTokenExpiresAt = clock.UtcNow.AddSeconds(Math.Max(60, lifetime - 600));
            return accessToken;
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or KeyNotFoundException or CryptographicException
            || exception is TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            LogFcmError(logger, exception.GetType().Name);
            return null;
        }
        finally
        {
            tokenGate.Release();
        }
    }

    /// <summary>JWT de la cuenta de servicio (RS256) para el flujo <c>jwt-bearer</c> de Google.</summary>
    public static string SignedAssertion(FirebaseServiceAccount account, DateTime now)
    {
        var issuedAt = new DateTimeOffset(now, TimeSpan.Zero).ToUnixTimeSeconds();
        var header = Base64Url("""{"alg":"RS256","typ":"JWT"}"""u8.ToArray());
        var payload = Base64Url(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["iss"] = account.ClientEmail,
            ["scope"] = Scope,
            ["aud"] = account.TokenUri.ToString(),
            ["iat"] = issuedAt,
            ["exp"] = issuedAt + 3600
        }));
        var signingInput = $"{header}.{payload}";
        using var rsa = RSA.Create();
        rsa.ImportFromPem(account.PrivateKeyPem);
        var signature = rsa.SignData(Encoding.ASCII.GetBytes(signingInput), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return $"{signingInput}.{Base64Url(signature)}";
    }

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public void Dispose() => tokenGate.Dispose();

    [LoggerMessage(Level = LogLevel.Warning, Message = "FCM respondió HTTP {Status}.")]
    private static partial void LogFcmStatus(ILogger logger, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se obtuvo el token de acceso de Google (HTTP {Status}).")]
    private static partial void LogTokenStatus(ILogger logger, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudo llamar a FCM ({Error}).")]
    private static partial void LogFcmError(ILogger logger, string error);
}

/// <summary>Sin cuenta de servicio configurada: no se envía nada (se avisa una sola vez en el log).</summary>
public sealed partial class DisabledPushSender(ILogger<DisabledPushSender> logger) : IPushSender
{
    private int warned;

    public Task<PushResult> SendAsync(string token, PushMessage message, CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref warned, 1) == 0) LogDisabled(logger);
        return Task.FromResult(PushResult.Disabled);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Push desactivado: no hay Firebase:ServiceAccountJson configurado.")]
    private static partial void LogDisabled(ILogger logger);
}
