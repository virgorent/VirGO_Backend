namespace VirGo.Domain.Providers;

/// <summary>Reseña persistida en la colección <c>reviews</c>.</summary>
public sealed record ReviewRecord(
    string Id,
    string TargetType,
    string TargetId,
    string AuthorId,
    string AuthorName,
    int Stars,
    string Text,
    string? BookingId,
    DateTime CreatedAt,
    ReviewReply? Reply);

public sealed record ReviewReply(string Text, DateTime At);
