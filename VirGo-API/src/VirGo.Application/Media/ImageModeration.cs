namespace VirGo.Application.Media;

/// <summary>Resultado de revisar una foto antes de publicarla (spec 907).</summary>
public enum ModerationVerdict
{
    Allowed,
    Blocked,
    Unavailable
}

/// <summary>Decisión de moderación. <see cref="Category"/> solo se usa en bitácora; nunca se devuelve al cliente.</summary>
public sealed record ModerationResult(ModerationVerdict Verdict, string? Category = null)
{
    public static readonly ModerationResult Allowed = new(ModerationVerdict.Allowed);

    public static readonly ModerationResult Unavailable = new(ModerationVerdict.Unavailable);

    public static ModerationResult Blocked(string category) => new(ModerationVerdict.Blocked, category);
}

/// <summary>Revisa una foto ya subida a <c>pending/</c> (spec 907). En producción es Amazon Rekognition.</summary>
public interface IImageModerator
{
    Task<ModerationResult> CheckAsync(string key, CancellationToken cancellationToken = default);
}

/// <summary>Etiqueta de moderación devuelta por el servicio (nombre, etiqueta padre y confianza 0–100).</summary>
public sealed record ModerationLabel(string Name, string? ParentName, float Confidence);

/// <summary>
/// Regla de bloqueo de la spec 907 sobre la taxonomía v7 de Rekognition. Bloquea si alguna etiqueta bloqueada
/// (o su padre) aparece con confianza de al menos <see cref="MinConfidence"/>.
/// </summary>
public static class ModerationPolicy
{
    public const float MinConfidence = 70f;

    // Categorías de nivel 1 que se bloquean completas.
    private static readonly HashSet<string> BlockedTopLevel = new(StringComparer.OrdinalIgnoreCase)
    {
        "Explicit",
        "Explicit Nudity", // nombre de la taxonomía v6; en v7 es nivel 2 de Explicit.
        "Violence",
        "Visually Disturbing",
        "Hate Symbols",
        "Rude Gestures"
    };

    // De "Non-Explicit Nudity of Intimate parts and Kissing" solo se bloquea lo íntimo; un beso o un torso
    // descubierto en una alberca son normales en fotos de eventos.
    private static readonly HashSet<string> BlockedSpecific = new(StringComparer.OrdinalIgnoreCase)
    {
        "Obstructed Intimate Parts",
        "Obstructed Female Nipple",
        "Obstructed Male Genitalia",
        "Partially Exposed Female Breast",
        "Partially Exposed Buttocks",
        "Implied Nudity"
    };

    public static IReadOnlyCollection<string> BlockedCategories => [.. BlockedTopLevel, .. BlockedSpecific];

    /// <summary>Devuelve la categoría que bloquea la foto, o null si se permite.</summary>
    public static string? FindBlocked(IEnumerable<ModerationLabel> labels)
    {
        foreach (var label in labels)
        {
            if (label.Confidence < MinConfidence) continue;
            if (IsBlocked(label.Name)) return label.Name;
            if (!string.IsNullOrEmpty(label.ParentName) && IsBlocked(label.ParentName)) return label.ParentName;
        }

        return null;
    }

    public static ModerationResult Evaluate(IEnumerable<ModerationLabel> labels) =>
        FindBlocked(labels) is { } category ? ModerationResult.Blocked(category) : ModerationResult.Allowed;

    private static bool IsBlocked(string name) => BlockedTopLevel.Contains(name) || BlockedSpecific.Contains(name);
}
