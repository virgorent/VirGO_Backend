namespace VirGo.Domain.Messaging;

/// <summary>Conversación entre un cliente y un salón o proveedor (specs 084–089).</summary>
public sealed class Conversation
{
    public required string Id { get; init; }
    public required string ClientId { get; init; }
    public required string TargetType { get; init; }
    public required string TargetId { get; init; }
    public required string TargetName { get; init; }
    public required string TargetUserId { get; init; }
    public required string LastMessage { get; init; }
    public required DateTime LastAt { get; init; }

    public bool HasParticipant(string userId) => ClientId == userId || TargetUserId == userId;
}

public sealed class ChatMessage
{
    public required string Id { get; init; }
    public required string ConversationId { get; init; }
    public required string SenderId { get; init; }
    public required string Text { get; init; }
    public required DateTime SentAt { get; init; }
    public DateTime? ReadAt { get; init; }
}
