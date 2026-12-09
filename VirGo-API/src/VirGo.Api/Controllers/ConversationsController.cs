using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VirGo.Api.Paging;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Application.Common;
using VirGo.Application.Jobs;
using VirGo.Application.Push;
using VirGo.Application.Messaging;
using VirGo.Application.Moderation;
using VirGo.Application.Safety;
using VirGo.Domain.Messaging;
using VirGo.Domain.Notifications;

namespace VirGo.Api.Controllers;

// Chat entre el cliente y el dueño de un salón o un proveedor (specs 084–089).
// Solo los dos participantes ven la conversación; a cualquier otra persona se le responde 404 para no revelar que existe.
[ApiController]
[Route("api/v1/conversations")]
[Authorize]
public sealed class ConversationsController(
    IConversationRepository conversations,
    IConversationTargetResolver targets,
    IUserRepository users,
    INoticeRepository notices,
    IJobPublisher jobs,
    IBlockRepository blocks,
    IClock clock) : ControllerBase
{
    public const int MaxTextLength = 1000;
    private const int LastMessageLength = 200;
    private static readonly string[] TargetTypes = ["venue", "provider"];
    private static readonly TimeSpan NoticeRetention = TimeSpan.FromDays(90);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        var pageErrors = PageQuery.TryCreate(page, pageSize, out var pageRequest);
        if (pageErrors.Count > 0) return ValidationProblem(pageErrors);

        var paged = PagedList.From(await conversations.ListForUserAsync(userId, pageRequest, cancellationToken), pageRequest);
        var data = new List<object>(paged.Items.Count);
        foreach (var item in paged.Items) data.Add(await ToResponseAsync(item, userId, cancellationToken));
        return Ok(new { data, page = PageQuery.Meta(paged) });
    }

    [HttpPost]
    [Authorize(Roles = "client")]
    public async Task<IActionResult> Start(StartConversationRequest? request, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var type = request?.Target?.Type;
        if (type is null || !TargetTypes.Contains(type, StringComparer.Ordinal)) errors["target.type"] = ["target.type debe ser venue o provider."];
        if (!Guid.TryParse(request?.Target?.Id, out var targetGuid)) errors["target.id"] = ["target.id debe ser un UUID válido."];
        var text = request?.Text?.Trim();
        if (text is not null) ValidateText(errors, text);
        if (errors.Count > 0) return ValidationProblem(errors);

        var target = await targets.ResolveAsync(type!, targetGuid.ToString("D"), cancellationToken);
        if (target is null) return ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal) { ["target.id"] = ["El destino debe existir y estar publicado."] });
        if (target.OwnerUserId == userId) return ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal) { ["target.id"] = ["No puedes escribirte a ti mismo."] });
        if (await blocks.IsBlockedEitherWayAsync(userId, target.OwnerUserId, cancellationToken)) return BlockedProblem();

        var now = clock.UtcNow;
        var (conversation, created) = await conversations.GetOrCreateAsync(new Conversation
        {
            Id = Guid.NewGuid().ToString("D"),
            ClientId = userId,
            TargetType = target.Type,
            TargetId = target.Id,
            TargetName = target.Name,
            TargetUserId = target.OwnerUserId,
            LastMessage = string.Empty,
            LastAt = now
        }, cancellationToken);

        if (!string.IsNullOrEmpty(text)) conversation = await SendAsync(conversation, userId, text, cancellationToken);
        var response = await ToResponseAsync(conversation, userId, cancellationToken);
        return created ? Created($"/api/v1/conversations/{conversation.Id}", response) : Ok(response);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Detail(string id, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        var conversation = await FindAsync(id, userId, cancellationToken);
        return conversation is null ? NotFound() : Ok(await ToResponseAsync(conversation, userId, cancellationToken));
    }

    [HttpGet("{id}/messages")]
    public async Task<IActionResult> Messages(string id, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        var conversation = await FindAsync(id, userId, cancellationToken);
        if (conversation is null) return NotFound();
        var pageErrors = PageQuery.TryCreate(page, pageSize, out var pageRequest);
        if (pageErrors.Count > 0) return ValidationProblem(pageErrors);

        var paged = PagedList.From(await conversations.ListMessagesAsync(conversation.Id, pageRequest, cancellationToken), pageRequest);
        // La página trae los más recientes; dentro de ella van del más antiguo al más nuevo, como se leen en el chat.
        var data = paged.Items.Reverse().Select(message => ToResponse(message, userId));
        return Ok(new { data, page = PageQuery.Meta(paged) });
    }

    [HttpPost("{id}/messages")]
    public async Task<IActionResult> Send(string id, SendMessageRequest? request, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        var conversation = await FindAsync(id, userId, cancellationToken);
        if (conversation is null) return NotFound();

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var text = request?.Text?.Trim() ?? string.Empty;
        ValidateText(errors, text);
        if (errors.Count > 0) return ValidationProblem(errors);
        var otherUserId = conversation.ClientId == userId ? conversation.TargetUserId : conversation.ClientId;
        if (await blocks.IsBlockedEitherWayAsync(userId, otherUserId, cancellationToken)) return BlockedProblem();

        var message = await SendMessageAsync(conversation, userId, text, cancellationToken);
        return Created($"/api/v1/conversations/{conversation.Id}/messages", ToResponse(message, userId));
    }

    [HttpPatch("{id}/read")]
    public async Task<IActionResult> Read(string id, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        var conversation = await FindAsync(id, userId, cancellationToken);
        if (conversation is null) return NotFound();
        await conversations.MarkReadAsync(conversation.Id, userId, clock.UtcNow, cancellationToken);
        return Ok(new { id = conversation.Id, unread = 0 });
    }

    private async Task<Conversation> SendAsync(Conversation conversation, string senderId, string text, CancellationToken cancellationToken)
    {
        var message = await SendMessageAsync(conversation, senderId, text, cancellationToken);
        return new Conversation
        {
            Id = conversation.Id, ClientId = conversation.ClientId, TargetType = conversation.TargetType, TargetId = conversation.TargetId,
            TargetName = conversation.TargetName, TargetUserId = conversation.TargetUserId, LastMessage = Clip(text, LastMessageLength), LastAt = message.SentAt
        };
    }

    private async Task<ChatMessage> SendMessageAsync(Conversation conversation, string senderId, string text, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var message = new ChatMessage { Id = Guid.NewGuid().ToString("D"), ConversationId = conversation.Id, SenderId = senderId, Text = text, SentAt = now };
        await conversations.AddMessageAsync(message, Clip(text, LastMessageLength), cancellationToken);

        // Aviso dentro de la app para la otra persona; el id del aviso es el del mensaje, así nunca se duplica.
        var recipient = conversation.ClientId == senderId ? conversation.TargetUserId : conversation.ClientId;
        var sender = conversation.ClientId == senderId ? (await users.FindByIdAsync(senderId, cancellationToken))?.Name ?? "Cliente" : conversation.TargetName;
        await notices.AddIfAbsentAsync(new Notice
        {
            Id = message.Id,
            UserId = recipient,
            Kind = "message",
            Title = Clip($"Nuevo mensaje de {sender}", 150),
            Body = Clip(text, 500),
            Link = $"/conversations/{conversation.Id}",
            Read = false,
            CreatedAt = now,
            PurgeAt = now.Add(NoticeRetention)
        }, cancellationToken);

        // 105 RF-13: push al otro participante, sin el texto del mensaje (pantalla de bloqueo).
        await jobs.PublishAsync(PushJobs.Create(recipient, PushMessages.MessageCreated(conversation.Id)), cancellationToken);
        return message;
    }

    private async Task<Conversation?> FindAsync(string id, string userId, CancellationToken cancellationToken) =>
        Guid.TryParse(id, out var parsed) ? await conversations.FindForParticipantAsync(parsed.ToString("D"), userId, cancellationToken) : null;

    private async Task<object> ToResponseAsync(Conversation conversation, string userId, CancellationToken cancellationToken)
    {
        var client = await users.FindByIdAsync(conversation.ClientId, cancellationToken);
        return new
        {
            id = conversation.Id,
            target = new { type = conversation.TargetType, id = conversation.TargetId, name = conversation.TargetName },
            clientName = client?.Name ?? DeletedAccountName,
            // Spec 113: id de la otra persona, para bloquearla o denunciarla desde el chat.
            otherUserId = conversation.ClientId == userId ? conversation.TargetUserId : conversation.ClientId,
            lastMessage = conversation.LastMessage,
            lastAt = conversation.LastAt,
            unread = await conversations.CountUnreadAsync(conversation.Id, userId, cancellationToken)
        };
    }

    private const string DeletedAccountName = "Cuenta eliminada";

    // Spec 113: un bloqueo en cualquier sentido impide escribir; no se dice quién bloqueó a quién.
    private ObjectResult BlockedProblem() =>
        Problem(statusCode: StatusCodes.Status403Forbidden, title: "No puedes enviar mensajes a esta persona.");

    private static object ToResponse(ChatMessage message, string userId) => new
    {
        id = message.Id,
        text = message.Text,
        sentAt = message.SentAt,
        mine = message.SenderId == userId,
        readAt = message.ReadAt
    };

    private static void ValidateText(Dictionary<string, string[]> errors, string text)
    {
        if (text.Length is 0 or > MaxTextLength) errors["text"] = [$"text debe tener entre 1 y {MaxTextLength} caracteres."];
        else TextModeration.Check(errors, "text", text);
    }

    private static string Clip(string text, int max) => text.Length <= max ? text : text[..max];

    private string? CurrentUserId()
    {
        var userId = User.FindFirstValue("sub");
        return string.IsNullOrWhiteSpace(userId) ? null : userId;
    }

    private ObjectResult ValidationProblem(Dictionary<string, string[]> errors)
    {
        var problem = new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "La solicitud tiene datos inválidos.",
            Instance = Request.Path
        };
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status400BadRequest,
            ContentTypes = ["application/problem+json"]
        };
    }
}

public sealed record ConversationTargetRequest(string? Type, string? Id);

public sealed record StartConversationRequest(ConversationTargetRequest? Target, string? Text);

public sealed record SendMessageRequest(string? Text);
