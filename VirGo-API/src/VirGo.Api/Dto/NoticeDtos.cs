using VirGo.Domain.Notifications;

namespace VirGo.Api.Dto;

public sealed record NoticeResponse(
    string Id,
    string? Type,
    string Title,
    string? Body,
    DateTime? ReadAt,
    DateTime? CreatedAt)
{
    public static NoticeResponse From(Notice notice) => new(
        notice.Id,
        notice.Kind,
        notice.Title,
        notice.Body,
        notice.ReadAt ?? (notice.Read ? notice.CreatedAt : null),
        notice.CreatedAt);
}
