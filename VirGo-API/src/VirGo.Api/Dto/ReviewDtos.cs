namespace VirGo.Api.Dto;

public sealed record CreateReviewRequest(string? TargetType, string? TargetId, string? BookingId, int? Stars, string? Text);

public sealed record ReplyReviewRequest(string? Text);

public sealed record UpdateReviewRequest(int? Stars, string? Text);

public sealed record ReviewReplyResponse(string Text, DateTime At);

public sealed record ReviewResponse(
    string Id,
    string AuthorName,
    int Stars,
    string Text,
    DateTime CreatedAt,
    ReviewReplyResponse? Reply,
    bool Mine = false);
