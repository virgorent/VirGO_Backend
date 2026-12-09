using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using VirGo.Application.Abstractions;

namespace VirGo.Application.Media;

/// <summary>Almacenamiento de fotos (spec 904). En producción es S3; la API nunca recibe los bytes de la foto.</summary>
public interface IMediaStorage
{
    bool IsConfigured { get; }

    /// <summary>URL prefirmada de <c>PUT</c> con el tipo de contenido fijo.</summary>
    Task<string> CreateUploadUrlAsync(string key, string contentType, long size, DateTime expiresAt, CancellationToken cancellationToken = default);

    /// <summary>Tamaño y primeros bytes del archivo subido, o null si no existe.</summary>
    Task<StoredObject?> ReadHeadAsync(string key, int bytes, CancellationToken cancellationToken = default);

    Task DeleteAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>Borra todos los archivos cuya llave empieza con <paramref name="prefix"/> (spec 018 RF-07).</summary>
    Task DeletePrefixAsync(string prefix, CancellationToken cancellationToken = default);

    /// <summary>Mueve un archivo validado de <c>pending/</c> a su ruta pública.</summary>
    Task PromoteAsync(string pendingKey, string finalKey, CancellationToken cancellationToken = default);

    /// <summary>URL pública por CloudFront (HTTPS).</summary>
    string PublicUrl(string key);
}

public sealed record StoredObject(long Size, byte[] Head);

public sealed record UploadTicket(string UploadUrl, string Url, string Key, DateTime ExpiresAt, string ContentType);

public enum UploadOutcomeKind
{
    Ok,
    Invalid,
    NotFound,
    NotConfigured,
    ModerationUnavailable
}

public sealed record UploadOutcome<T>(UploadOutcomeKind Kind, T? Value = default, Dictionary<string, string[]>? Errors = null);

/// <summary>Reconoce JPG y PNG por sus bytes reales, no por la extensión.</summary>
public static class ImageSignature
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Devuelve <c>image/jpeg</c>, <c>image/png</c> o null.</summary>
    public static string? Detect(ReadOnlySpan<byte> head)
    {
        if (head.StartsWith(Png)) return "image/png";
        if (head.StartsWith(Jpeg)) return "image/jpeg";
        return null;
    }
}

/// <summary>
/// Subida de fotos con URL prefirmada (spec 904 v0.2.0): la API entrega la URL, el teléfono sube directo a S3
/// y después confirma; la API revisa tamaño y bytes reales y borra el archivo si no es una imagen válida.
/// Antes de publicarla, la foto pasa por moderación de contenido (spec 907).
/// </summary>
public sealed partial class UploadHandler(IMediaStorage storage, IClock clock, IImageModerator moderator)
{
    public const long MaxBytes = 5 * 1024 * 1024;
    public static readonly TimeSpan Validity = TimeSpan.FromMinutes(5);

    private static readonly Dictionary<string, string> Folders = new(StringComparer.Ordinal)
    {
        ["venue_photo"] = "venues",
        ["provider_photo"] = "providers",
        ["floor_plan"] = "floor-plans"
    };

    private static readonly Dictionary<string, string> Extensions = new(StringComparer.Ordinal)
    {
        ["image/jpeg"] = "jpg",
        ["image/png"] = "png"
    };

    public async Task<UploadOutcome<UploadTicket>> CreateAsync(string userId, string? purpose, string? contentType, long? size, CancellationToken cancellationToken = default)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (purpose is null || !Folders.ContainsKey(purpose)) errors["purpose"] = ["purpose debe ser venue_photo, provider_photo o floor_plan."];
        if (contentType is null || !Extensions.ContainsKey(contentType)) errors["contentType"] = ["Solo se aceptan image/jpeg o image/png."];
        if (size is null or < 1 or > MaxBytes) errors["size"] = ["La foto debe pesar entre 1 byte y 5 MB."];
        if (errors.Count > 0) return new(UploadOutcomeKind.Invalid, Errors: errors);
        if (!storage.IsConfigured) return new(UploadOutcomeKind.NotConfigured);

        // Se sube a pending/ (expira en 1 día si no se confirma) con el tamaño firmado; al confirmar pasa a uploads/.
        var key = $"{PendingPrefix}{Folders[purpose!]}/{Owner(userId)}/{Guid.NewGuid():N}.{Extensions[contentType!]}";
        var expiresAt = clock.UtcNow.Add(Validity);
        var uploadUrl = await storage.CreateUploadUrlAsync(key, contentType!, size!.Value, expiresAt, cancellationToken);
        return new(UploadOutcomeKind.Ok, new UploadTicket(uploadUrl, storage.PublicUrl(FinalKey(key)), key, expiresAt, contentType!));
    }

    public async Task<UploadOutcome<string>> ConfirmAsync(string userId, string? key, CancellationToken cancellationToken = default)
    {
        // Solo se confirman llaves de la propia persona; la llave no se usa sin validar su forma completa.
        var match = key is null ? null : KeyPattern().Match(key);
        if (match is null || !match.Success || match.Groups["owner"].Value != Owner(userId))
        {
            return new(UploadOutcomeKind.Invalid, Errors: new(StringComparer.Ordinal) { ["key"] = ["key no corresponde a una subida tuya."] });
        }

        if (!storage.IsConfigured) return new(UploadOutcomeKind.NotConfigured);
        var stored = await storage.ReadHeadAsync(key!, 16, cancellationToken);
        if (stored is null) return new(UploadOutcomeKind.NotFound);

        var expected = match.Groups["ext"].Value == "png" ? "image/png" : "image/jpeg";
        string? problem = null;
        if (stored.Size is < 1 or > MaxBytes) problem = "La foto debe pesar entre 1 byte y 5 MB.";
        else if (ImageSignature.Detect(stored.Head) != expected) problem = "El archivo no es una imagen JPG o PNG válida.";
        if (problem is not null)
        {
            await storage.DeleteAsync(key!, cancellationToken);
            return new(UploadOutcomeKind.Invalid, Errors: new(StringComparer.Ordinal) { ["file"] = [problem] });
        }

        // 907: la foto no se publica sin revisión. Si el servicio falla, queda en pending/ (expira en 1 día).
        var moderation = await moderator.CheckAsync(key!, cancellationToken);
        if (moderation.Verdict == ModerationVerdict.Unavailable) return new(UploadOutcomeKind.ModerationUnavailable);
        if (moderation.Verdict == ModerationVerdict.Blocked)
        {
            await storage.DeleteAsync(key!, cancellationToken);
            return new(UploadOutcomeKind.Invalid, Errors: new(StringComparer.Ordinal) { ["file"] = [BlockedMessage] });
        }

        var finalKey = FinalKey(key!);
        await storage.PromoteAsync(key!, finalKey, cancellationToken);
        return new(UploadOutcomeKind.Ok, storage.PublicUrl(finalKey));
    }

    public const string BlockedMessage = "La foto no está permitida: contiene contenido inapropiado.";

    public const string PendingPrefix = "pending/";

    public const string PublicPrefix = "uploads/";

    public static string FinalKey(string pendingKey) => PublicPrefix + pendingKey[PendingPrefix.Length..];

    /// <summary>Carpetas con las fotos de una persona, subidas o pendientes (spec 018 RF-07).</summary>
    public static IEnumerable<string> OwnerPrefixes(string userId)
    {
        var owner = Owner(userId);
        foreach (var root in new[] { PendingPrefix, PublicPrefix })
        {
            foreach (var folder in Folders.Values) yield return $"{root}{folder}/{owner}/";
        }
    }

    // El id interno no aparece en la URL pública: se usa un hash corto.
    public static string Owner(string userId) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(userId)))[..24];

    [GeneratedRegex(@"^pending/(?:venues|providers|floor-plans)/(?<owner>[0-9a-f]{24})/[0-9a-f]{32}\.(?<ext>jpg|png)$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex KeyPattern();
}
