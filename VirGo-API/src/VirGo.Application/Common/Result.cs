namespace VirGo.Application.Common;

public sealed record Result<T>(bool IsSuccess, T? Value, string? Error);

// La paginación vive en Paging.cs (spec 103).
