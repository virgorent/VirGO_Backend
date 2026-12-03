using MongoDB.Bson;
using MongoDB.Driver;
using VirGo.Application.Common;
using VirGo.Application.Marketplace;
using VirGo.Application.Messaging;
using VirGo.Domain.Messaging;

namespace VirGo.Infrastructure;

public sealed class InMemoryConversationRepository : IConversationRepository
{
    private readonly List<Conversation> conversations = [];
    private readonly List<ChatMessage> messages = [];
    private readonly Lock gate = new();

    internal void RemoveForParticipant(string userId)
    {
        lock (gate)
        {
            var ids = conversations.Where(item => item.ClientId == userId || item.TargetUserId == userId).Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
            conversations.RemoveAll(item => ids.Contains(item.Id));
            messages.RemoveAll(message => ids.Contains(message.ConversationId));
        }
    }

    public Task<IReadOnlyList<Conversation>> ListForUserAsync(string userId, PageRequest? page = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        page ??= PageRequest.First;
        lock (gate)
        {
            return Task.FromResult<IReadOnlyList<Conversation>>(conversations.Where(item => item.HasParticipant(userId))
                .OrderByDescending(item => item.LastAt).ThenBy(item => item.Id, StringComparer.Ordinal)
                .Skip(page.Skip).Take(page.Fetch).ToArray());
        }
    }

    public Task<Conversation?> FindForParticipantAsync(string id, string userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate) return Task.FromResult(conversations.FirstOrDefault(item => item.Id == id && item.HasParticipant(userId)));
    }

    public Task<(Conversation Conversation, bool Created)> GetOrCreateAsync(Conversation conversation, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            var existing = conversations.FirstOrDefault(item => item.ClientId == conversation.ClientId
                && item.TargetType == conversation.TargetType && item.TargetId == conversation.TargetId);
            if (existing is not null) return Task.FromResult((existing, false));
            conversations.Add(conversation);
            return Task.FromResult((conversation, true));
        }
    }

    public Task AddMessageAsync(ChatMessage message, string lastMessage, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            messages.Add(message);
            var index = conversations.FindIndex(item => item.Id == message.ConversationId);
            if (index >= 0)
            {
                var current = conversations[index];
                conversations[index] = new Conversation
                {
                    Id = current.Id, ClientId = current.ClientId, TargetType = current.TargetType, TargetId = current.TargetId,
                    TargetName = current.TargetName, TargetUserId = current.TargetUserId, LastMessage = lastMessage, LastAt = message.SentAt
                };
            }
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ChatMessage>> ListMessagesAsync(string conversationId, PageRequest? page = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        page ??= PageRequest.First;
        lock (gate)
        {
            return Task.FromResult<IReadOnlyList<ChatMessage>>(messages.Where(item => item.ConversationId == conversationId)
                .OrderByDescending(item => item.SentAt).ThenByDescending(item => item.Id, StringComparer.Ordinal)
                .Skip(page.Skip).Take(page.Fetch).ToArray());
        }
    }

    public Task<int> CountUnreadAsync(string conversationId, string readerId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate) return Task.FromResult(messages.Count(item => item.ConversationId == conversationId && item.SenderId != readerId && item.ReadAt is null));
    }

    public Task MarkReadAsync(string conversationId, string readerId, DateTime now, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            for (var index = 0; index < messages.Count; index++)
            {
                var item = messages[index];
                if (item.ConversationId != conversationId || item.SenderId == readerId || item.ReadAt is not null) continue;
                messages[index] = new ChatMessage
                {
                    Id = item.Id, ConversationId = item.ConversationId, SenderId = item.SenderId, Text = item.Text, SentAt = item.SentAt, ReadAt = now
                };
            }
        }

        return Task.CompletedTask;
    }
}

public sealed class MongoConversationRepository(IMongoDatabase database) : IConversationRepository
{
    private static readonly FilterDefinitionBuilder<BsonDocument> Filter = Builders<BsonDocument>.Filter;
    private readonly IMongoCollection<BsonDocument> conversations = database.GetCollection<BsonDocument>("conversations");
    private readonly IMongoCollection<BsonDocument> messages = database.GetCollection<BsonDocument>("messages");

    public async Task<IReadOnlyList<Conversation>> ListForUserAsync(string userId, PageRequest? page = null, CancellationToken cancellationToken = default)
    {
        page ??= PageRequest.First;
        var documents = await conversations.Find(Participant(userId))
            .Sort(Builders<BsonDocument>.Sort.Descending("lastAt").Ascending("_id"))
            .Skip(page.Skip).Limit(page.Fetch).ToListAsync(cancellationToken);
        return documents.Select(ToConversation).ToArray();
    }

    public async Task<Conversation?> FindForParticipantAsync(string id, string userId, CancellationToken cancellationToken = default)
    {
        var document = await conversations.Find(Filter.And(Filter.Eq("_id", id), Participant(userId))).FirstOrDefaultAsync(cancellationToken);
        return document is null ? null : ToConversation(document);
    }

    public async Task<(Conversation Conversation, bool Created)> GetOrCreateAsync(Conversation conversation, CancellationToken cancellationToken = default)
    {
        var existing = await FindExistingAsync(conversation, cancellationToken);
        if (existing is not null) return (existing, false);
        try
        {
            await conversations.InsertOneAsync(new BsonDocument
            {
                ["_id"] = conversation.Id,
                ["clientId"] = conversation.ClientId,
                ["target"] = new BsonDocument { ["type"] = conversation.TargetType, ["id"] = conversation.TargetId, ["name"] = conversation.TargetName },
                ["targetUserId"] = conversation.TargetUserId,
                ["lastMessage"] = conversation.LastMessage,
                ["lastAt"] = new BsonDateTime(conversation.LastAt)
            }, cancellationToken: cancellationToken);
            return (conversation, true);
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            // Dos peticiones a la vez: gana la primera y se devuelve esa.
            return (await FindExistingAsync(conversation, cancellationToken) ?? conversation, false);
        }
    }

    public async Task AddMessageAsync(ChatMessage message, string lastMessage, CancellationToken cancellationToken = default)
    {
        await messages.InsertOneAsync(new BsonDocument
        {
            ["_id"] = message.Id,
            ["conversationId"] = message.ConversationId,
            ["senderId"] = message.SenderId,
            ["text"] = message.Text,
            ["sentAt"] = new BsonDateTime(message.SentAt)
        }, cancellationToken: cancellationToken);
        await conversations.UpdateOneAsync(
            Filter.Eq("_id", message.ConversationId),
            Builders<BsonDocument>.Update.Set("lastMessage", lastMessage).Set("lastAt", new BsonDateTime(message.SentAt)),
            cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<ChatMessage>> ListMessagesAsync(string conversationId, PageRequest? page = null, CancellationToken cancellationToken = default)
    {
        page ??= PageRequest.First;
        var documents = await messages.Find(Filter.Eq("conversationId", conversationId))
            .Sort(Builders<BsonDocument>.Sort.Descending("sentAt").Descending("_id"))
            .Skip(page.Skip).Limit(page.Fetch).ToListAsync(cancellationToken);
        return documents.Select(document => new ChatMessage
        {
            Id = document["_id"].AsString,
            ConversationId = document["conversationId"].AsString,
            SenderId = document["senderId"].AsString,
            Text = document["text"].AsString,
            SentAt = document["sentAt"].ToUniversalTime(),
            ReadAt = document.TryGetValue("readAt", out var readAt) && readAt.IsValidDateTime ? readAt.ToUniversalTime() : null
        }).ToArray();
    }

    public async Task<int> CountUnreadAsync(string conversationId, string readerId, CancellationToken cancellationToken = default) =>
        (int)await messages.CountDocumentsAsync(Unread(conversationId, readerId), cancellationToken: cancellationToken);

    public Task MarkReadAsync(string conversationId, string readerId, DateTime now, CancellationToken cancellationToken = default) =>
        messages.UpdateManyAsync(Unread(conversationId, readerId), Builders<BsonDocument>.Update.Set("readAt", new BsonDateTime(now)), cancellationToken: cancellationToken);

    private async Task<Conversation?> FindExistingAsync(Conversation conversation, CancellationToken cancellationToken)
    {
        var filter = Filter.And(
            Filter.Eq("clientId", conversation.ClientId),
            Filter.Eq("target.type", conversation.TargetType),
            Filter.Eq("target.id", conversation.TargetId));
        var document = await conversations.Find(filter).FirstOrDefaultAsync(cancellationToken);
        return document is null ? null : ToConversation(document);
    }

    private static FilterDefinition<BsonDocument> Participant(string userId) =>
        Filter.Or(Filter.Eq("clientId", userId), Filter.Eq("targetUserId", userId));

    private static FilterDefinition<BsonDocument> Unread(string conversationId, string readerId) => Filter.And(
        Filter.Eq("conversationId", conversationId),
        Filter.Ne("senderId", readerId),
        Filter.Exists("readAt", false));

    private static Conversation ToConversation(BsonDocument document)
    {
        var target = document["target"].AsBsonDocument;
        return new Conversation
        {
            Id = document["_id"].AsString,
            ClientId = document["clientId"].AsString,
            TargetType = target["type"].AsString,
            TargetId = target["id"].AsString,
            TargetName = target["name"].AsString,
            TargetUserId = document["targetUserId"].AsString,
            LastMessage = document.GetValue("lastMessage", string.Empty).AsString,
            LastAt = document["lastAt"].ToUniversalTime()
        };
    }
}

/// <summary>
/// Resuelve el destino de una conversación: salones publicados y, cuando exista la colección, proveedores publicados.
/// </summary>
// Resuelve salones y proveedores con sus repositorios, así funciona igual en MongoDB y en memoria.
public sealed class ConversationTargetResolver(IVenueRepository venues, VirGo.Application.Providers.IProviderRepository providers) : IConversationTargetResolver
{
    public async Task<ConversationTarget?> ResolveAsync(string type, string id, CancellationToken cancellationToken = default)
    {
        if (type == "venue")
        {
            var venue = await venues.FindPublishedAsync(id, cancellationToken);
            return venue is null ? null : new ConversationTarget(type, venue.Id, Clip(venue.Name), venue.OwnerId);
        }

        if (type != "provider") return null;
        var provider = await providers.FindPublishedAsync(id, cancellationToken);
        return provider is null ? null : new ConversationTarget(type, provider.Id, Clip(provider.BusinessName), provider.UserId);
    }

    private static string Clip(string value) => value.Length <= 100 ? value : value[..100];
}
