using System.Collections.Concurrent;
using Amazon.Rekognition;
using Amazon.Rekognition.Model;
using Amazon.Runtime;
using Microsoft.Extensions.Logging;
using VirGo.Application.Media;
using ModerationLabel = VirGo.Application.Media.ModerationLabel;

namespace VirGo.Infrastructure.Media;

/// <summary>
/// Moderación con Amazon Rekognition <c>DetectModerationLabels</c> (spec 907). Rekognition lee la foto directo
/// de S3 con el rol de la Lambda; la API no descarga la imagen. Si el servicio falla, la foto no se publica.
/// </summary>
public sealed partial class RekognitionImageModerator(IAmazonRekognition rekognition, string bucket, ILogger<RekognitionImageModerator> logger) : IImageModerator
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public async Task<ModerationResult> CheckAsync(string key, CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            var response = await rekognition.DetectModerationLabelsAsync(BuildRequest(bucket, key), timeout.Token);
            var labels = (response.ModerationLabels ?? [])
                .Select(label => new ModerationLabel(label.Name ?? string.Empty, label.ParentName, label.Confidence ?? 0f));
            var result = ModerationPolicy.Evaluate(labels);
            // Solo la decisión y la categoría; nunca la llave de la foto.
            if (result.Verdict == ModerationVerdict.Blocked) LogBlocked(logger, result.Category!);
            return result;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogUnavailable(logger, "timeout");
            return ModerationResult.Unavailable;
        }
        catch (AmazonServiceException exception)
        {
            LogUnavailable(logger, exception.ErrorCode ?? exception.GetType().Name);
            return ModerationResult.Unavailable;
        }
        catch (HttpRequestException)
        {
            LogUnavailable(logger, "network");
            return ModerationResult.Unavailable;
        }
    }

    public static DetectModerationLabelsRequest BuildRequest(string bucket, string key) => new()
    {
        Image = new Image { S3Object = new S3Object { Bucket = bucket, Name = key } },
        MinConfidence = ModerationPolicy.MinConfidence
    };

    [LoggerMessage(EventId = 9071, Level = LogLevel.Information, Message = "Image moderation blocked an upload. Category: {Category}")]
    private static partial void LogBlocked(ILogger logger, string category);

    [LoggerMessage(EventId = 9072, Level = LogLevel.Warning, Message = "Image moderation unavailable; upload not published. Reason: {Reason}")]
    private static partial void LogUnavailable(ILogger logger, string reason);
}

/// <summary>Moderación en memoria para desarrollo local y pruebas: permite todo salvo lo que se marque.</summary>
public sealed class InMemoryImageModerator : IImageModerator
{
    private readonly ConcurrentDictionary<string, ModerationResult> results = new(StringComparer.Ordinal);

    public Task<ModerationResult> CheckAsync(string key, CancellationToken cancellationToken = default) =>
        Task.FromResult(results.TryGetValue(key, out var result) ? result : ModerationResult.Allowed);

    /// <summary>Hace que la foto con esa llave se bloquee.</summary>
    public void Block(string key, string category = "Explicit") => results[key] = ModerationResult.Blocked(category);

    /// <summary>Simula que el servicio no responde para esa llave.</summary>
    public void FailOn(string key) => results[key] = ModerationResult.Unavailable;
}
