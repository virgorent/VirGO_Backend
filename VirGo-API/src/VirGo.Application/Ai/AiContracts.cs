namespace VirGo.Application.Ai;

/// <summary>Configuración del asistente (spec 906). Sección <c>Assistant</c>; apagado por defecto.</summary>
public sealed class AssistantOptions
{
    public bool Enabled { get; init; }

    /// <summary>Modelo de Gemini. Cuentas nuevas: <c>gemini-3.5-flash-lite</c>.</summary>
    public string ModelId { get; init; } = "gemini-3.5-flash-lite";

    public int MaxOutputTokens { get; init; } = 600;

    public int DailyLimitPerUser { get; init; } = 20;

    /// <summary>Tope de peticiones al día para toda la app; protege la cuota gratuita.</summary>
    public int GlobalDailyLimit { get; init; } = 500;
}

/// <summary>Petición al modelo: instrucciones fijas, texto del usuario y esquema JSON de la respuesta.</summary>
public sealed record AiRequest(string SystemInstruction, IReadOnlyList<AiTurn> Turns, string ResponseSchemaJson, int MaxOutputTokens);

public sealed record AiTurn(string Role, string Text);

public enum AiStatus
{
    Ok,
    Disabled,
    QuotaExceeded,
    Unavailable
}

/// <summary>Resultado del modelo: <see cref="Json"/> solo cuando <see cref="Status"/> es <see cref="AiStatus.Ok"/>.</summary>
public sealed record AiResult(AiStatus Status, string? Json = null)
{
    public static AiResult Fail(AiStatus status) => new(status);
}

/// <summary>Proveedor de texto (Gemini). Nunca lanza por fallas del proveedor: las devuelve en <see cref="AiResult"/>.</summary>
public interface IAiTextGenerator
{
    Task<AiResult> GenerateAsync(AiRequest request, CancellationToken cancellationToken = default);
}

public enum AiUsageDecision
{
    Allowed,
    UserLimitReached,
    GlobalLimitReached
}

/// <summary>Cuenta las peticiones del día por persona y para toda la app (RF-03 y RF-04).</summary>
public interface IAiUsageLimiter
{
    Task<AiUsageDecision> TryConsumeAsync(string userId, CancellationToken cancellationToken = default);
}

/// <summary>Resultado de un caso de uso de IA, ya traducido a lo que la API responde.</summary>
public sealed record AiOutcome<T>(AiOutcomeKind Kind, T? Value = default, IDictionary<string, string[]>? Errors = null);

public enum AiOutcomeKind
{
    Ok,
    Invalid,
    NotFound,
    Disabled,
    UserLimitReached,
    Unavailable
}
