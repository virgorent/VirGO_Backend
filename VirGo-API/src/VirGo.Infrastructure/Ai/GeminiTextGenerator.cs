using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using VirGo.Application.Ai;

namespace VirGo.Infrastructure.Ai;

/// <summary>
/// Gemini por HTTP (spec 906), con la clave del plan gratuito que vive en SSM (<c>Gemini:ApiKey</c>).
/// Nunca registra la clave ni el contenido de las conversaciones; solo el resultado técnico.
/// </summary>
public sealed partial class GeminiTextGenerator(HttpClient http, string apiKey, string model, ILogger<GeminiTextGenerator> logger) : IAiTextGenerator
{
    public async Task<AiResult> GenerateAsync(AiRequest request, CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = request.SystemInstruction }) },
            ["contents"] = new JsonArray(request.Turns
                .Select(turn => (JsonNode)new JsonObject
                {
                    ["role"] = turn.Role == "assistant" ? "model" : "user",
                    ["parts"] = new JsonArray(new JsonObject { ["text"] = turn.Text })
                })
                .ToArray()),
            ["generationConfig"] = new JsonObject
            {
                ["responseMimeType"] = "application/json",
                ["responseJsonSchema"] = JsonNode.Parse(request.ResponseSchemaJson),
                ["maxOutputTokens"] = request.MaxOutputTokens,
                ["temperature"] = 0.7
            }
        };

        using var message = new HttpRequestMessage(HttpMethod.Post, $"v1beta/models/{Uri.EscapeDataString(model)}:generateContent")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
        };
        message.Headers.Add("x-goog-api-key", apiKey);

        try
        {
            using var response = await http.SendAsync(message, cancellationToken);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                LogProviderStatus(logger, (int)response.StatusCode);
                return AiResult.Fail(AiStatus.QuotaExceeded);
            }

            if (!response.IsSuccessStatusCode)
            {
                LogProviderStatus(logger, (int)response.StatusCode);
                return AiResult.Fail(AiStatus.Unavailable);
            }

            using var document = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(cancellationToken));
            var text = ReadText(document.RootElement, out var finishReason);
            if (text is null)
            {
                LogEmptyAnswer(logger, finishReason ?? "sin candidato");
                return AiResult.Fail(AiStatus.Unavailable);
            }

            return new AiResult(AiStatus.Ok, text);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException && !cancellationToken.IsCancellationRequested)
        {
            LogProviderFailure(logger, exception.GetType().Name);
            return AiResult.Fail(AiStatus.Unavailable);
        }
    }

    public static string? ReadText(JsonElement root, out string? finishReason)
    {
        finishReason = null;
        if (!root.TryGetProperty("candidates", out var candidates) || candidates.ValueKind != JsonValueKind.Array || candidates.GetArrayLength() == 0) return null;
        var candidate = candidates[0];
        finishReason = candidate.TryGetProperty("finishReason", out var reason) ? reason.GetString() : null;
        if (finishReason is not (null or "STOP" or "MAX_TOKENS")) return null;
        if (!candidate.TryGetProperty("content", out var content) || !content.TryGetProperty("parts", out var parts)) return null;
        var text = string.Concat(parts.EnumerateArray().Select(part => part.TryGetProperty("text", out var value) ? value.GetString() : null));
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Gemini respondió HTTP {Status}.")]
    private static partial void LogProviderStatus(ILogger logger, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Gemini no devolvió texto (motivo: {Reason}).")]
    private static partial void LogEmptyAnswer(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No se pudo llamar a Gemini ({Error}).")]
    private static partial void LogProviderFailure(ILogger logger, string error);
}

/// <summary>Sin clave o con el asistente apagado: no llama a ningún proveedor.</summary>
public sealed class DisabledAiTextGenerator : IAiTextGenerator
{
    public Task<AiResult> GenerateAsync(AiRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(AiResult.Fail(AiStatus.Disabled));
}
