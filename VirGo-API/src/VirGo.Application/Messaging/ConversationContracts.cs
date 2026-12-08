using VirGo.Application.Common;
using VirGo.Domain.Messaging;

namespace VirGo.Application.Messaging;

public interface IConversationRepository
{
    /// <summary>Conversaciones donde la persona es el cliente o el destino, la más reciente primero.</summary>
    Task<IReadOnlyList<Conversation>> ListForUserAsync(string userId, PageRequest? page = null, CancellationToken cancellationToken = default);

    /// <summary>Solo devuelve la conversación si <paramref name="userId"/> participa en ella.</summary>
    Task<Conversation?> FindForParticipantAsync(string id, string userId, CancellationToken cancellationToken = default);

    /// <summary>Crea la conversación o, si ya existe una del mismo cliente con el mismo destino, devuelve esa (created = false).</summary>
    Task<(Conversation Conversation, bool Created)> GetOrCreateAsync(Conversation conversation, CancellationToken cancellationToken = default);

    /// <summary>Guarda el mensaje y actualiza el último mensaje de la conversación.</summary>
    Task AddMessageAsync(ChatMessage message, string lastMessage, CancellationToken cancellationToken = default);

    /// <summary>Mensajes de la conversación, el más reciente primero.</summary>
    Task<IReadOnlyList<ChatMessage>> ListMessagesAsync(string conversationId, PageRequest? page = null, CancellationToken cancellationToken = default);

    Task<int> CountUnreadAsync(string conversationId, string readerId, CancellationToken cancellationToken = default);

    /// <summary>Marca como leídos los mensajes que la otra persona envió.</summary>
    Task MarkReadAsync(string conversationId, string readerId, DateTime now, CancellationToken cancellationToken = default);
}

/// <summary>Nombre y dueño de un salón o proveedor publicado.</summary>
public sealed record ConversationTarget(string Type, string Id, string Name, string OwnerUserId);

public interface IConversationTargetResolver
{
    Task<ConversationTarget?> ResolveAsync(string type, string id, CancellationToken cancellationToken = default);
}
