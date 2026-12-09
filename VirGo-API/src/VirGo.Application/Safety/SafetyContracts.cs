namespace VirGo.Application.Safety;

// Spec 113: denuncias y bloqueos entre usuarios (requisito de Google Play para contenido de usuarios).

/// <summary>Denuncia de un usuario sobre otra persona o un contenido. Se guarda para revisión; no se muestra a nadie.</summary>
public sealed record Report(
    string Id,
    string UserId,
    string TargetType,
    string TargetId,
    string Reason,
    string? Details,
    string Status,
    DateTime CreatedAt);

/// <summary><see cref="UserId"/> bloqueó a <see cref="BlockedUserId"/>.</summary>
public sealed record Block(string Id, string UserId, string BlockedUserId, DateTime CreatedAt);

public interface IReportRepository
{
    /// <summary>Guarda la denuncia; si la misma persona ya denunció el mismo objetivo, devuelve la existente sin duplicarla.</summary>
    Task<Report> AddIfAbsentAsync(Report report, CancellationToken cancellationToken = default);
}

public interface IBlockRepository
{
    /// <summary>Idempotente: bloquear dos veces deja un solo bloqueo.</summary>
    Task AddAsync(Block block, CancellationToken cancellationToken = default);

    Task RemoveAsync(string userId, string blockedUserId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Block>> ListAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>True si cualquiera de los dos bloqueó al otro.</summary>
    Task<bool> IsBlockedEitherWayAsync(string firstUserId, string secondUserId, CancellationToken cancellationToken = default);
}

public static class SafetyCatalog
{
    public static readonly string[] TargetTypes = ["user", "message", "review", "venue", "provider"];
    public static readonly string[] Reasons = ["spam", "inappropriate", "harassment", "fraud", "other"];
    public const int MaxDetailsLength = 500;
}
