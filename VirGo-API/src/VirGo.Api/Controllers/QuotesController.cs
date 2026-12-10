using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Application.Marketplace;
using VirGo.Application.Moderation;
using VirGo.Api.Dto;
using VirGo.Api.Paging;
using VirGo.Application.Common;
using VirGo.Application.Jobs;
using VirGo.Application.Providers;
using VirGo.Domain.Marketplace;

namespace VirGo.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/quotes")]
public sealed class QuotesController(QuoteHandler handler, IUserRepository users, IQuoteRepository quotes, IVenueRepository venues, IProviderRepository providers, IClock clock, IJobPublisher jobs) : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = "client")]
    public async Task<IActionResult> Create(CreateQuoteRequest request, CancellationToken cancellationToken)
    {
        var user = await GetCurrentUser(cancellationToken);
        if (user is null)
        {
            return Unauthorized();
        }

        var errors = ValidateCreate(request, out var eventDate);
        if (errors.Count > 0)
        {
            return ValidationProblem(errors);
        }

        var result = await handler.HandleAsync(new CreateQuoteCommand(
            user.Id,
            user.Name,
            request.Target!.Type ?? "venue",
            request.Target.Id!,
            request.EventId ?? string.Empty,
            request.EventType!,
            eventDate,
            request.Guests,
            request.RequestedServices ?? [],
            request.Message), cancellationToken);
        if (result.InvalidInput)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "La solicitud de cotización es inválida.");
        }

        return result.Quote is null ? NotFound() : Created($"/api/v1/quotes/{result.Quote.Id}", QuoteView.From(result.Quote));
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var pageErrors = PageQuery.TryCreate(page, pageSize, out var pageRequest);
        if (pageErrors.Count > 0) return ValidationProblem(pageErrors);
        var ownedVenues = await venues.ListOwnedAsync(userId, cancellationToken);
        var provider = await providers.FindByUserAsync(userId, cancellationToken);
        var targetIds = ownedVenues.Select(venue => venue.Id).Concat(provider is null ? [] : [provider.Id]).ToArray();
        var paged = PagedList.From(await quotes.ListVisibleAsync(userId, targetIds, pageRequest, cancellationToken), pageRequest);
        return Ok(new { data = paged.Items.Select(QuoteView.From), page = PageQuery.Meta(paged) });
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Get(string id, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId) || !Guid.TryParse(id, out var parsedId)) return NotFound();
        var ownedVenues = await venues.ListOwnedAsync(userId, cancellationToken);
        var provider = await providers.FindByUserAsync(userId, cancellationToken);
        var targetIds = ownedVenues.Select(venue => venue.Id).Concat(provider is null ? [] : [provider.Id]).ToArray();
        var quote = await quotes.FindVisibleAsync(parsedId.ToString("D"), userId, targetIds, cancellationToken);
        return quote is null ? NotFound() : Ok(QuoteView.From(quote));
    }

    [HttpPost("{id}/response")]
    [Authorize(Roles = "owner,provider")]
    public async Task<IActionResult> Respond(string id, QuoteResponseRequest? request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue("sub");
        // La nota se guarda en quotes.response.note (máximo 1000 en db/schema/quotes.json).
        if (string.IsNullOrWhiteSpace(userId) || !Guid.TryParse(id, out var parsedId) || request?.Total is null || request.Total <= 0
            || request.Deposit < 0 || request.Deposit > request.Total || request.Message?.Length > 1000)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "La respuesta de cotización es inválida.");
        }
        if (TextModeration.IsOffensive(request.Message))
        {
            return ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal) { ["message"] = [TextModeration.ErrorMessage] });
        }

        var ownedVenues = await venues.ListOwnedAsync(userId, cancellationToken);
        var provider = await providers.FindByUserAsync(userId, cancellationToken);
        var targetIds = ownedVenues.Select(venue => venue.Id).Concat(provider is null ? [] : [provider.Id]).ToArray();
        var quote = await quotes.FindVisibleAsync(parsedId.ToString("D"), userId, targetIds, cancellationToken);
        var ownsTarget = quote is not null && (quote.TargetType == "venue" && User.IsInRole("owner") && ownedVenues.Any(venue => venue.Id == quote.TargetId)
            || quote.TargetType == "provider" && User.IsInRole("provider") && provider?.Id == quote.TargetId);
        if (!ownsTarget) return NotFound();
        if (IsExpired(quote!) || quote!.Status != "sent") return Conflict();
        var answeredAt = clock.UtcNow;
        var updated = await quotes.UpdateAsync(Transition(quote, "answered", new QuoteResponse
        {
            Total = request.Total.Value,
            Deposit = request.Deposit,
            Message = request.Message,
            ValidUntil = answeredAt.AddDays(15)
        }), "sent", cancellationToken);
        if (updated is null) return Conflict();

        // 105 RF-06: aviso y push al cliente, fuera de la petición.
        await jobs.PublishAsync(new JobMessage(JobTypes.QuoteAnswered, new Dictionary<string, string>
        {
            ["quoteId"] = updated.Id,
            ["clientId"] = updated.ClientId
        }), cancellationToken);
        return Ok(QuoteView.From(updated));
    }

    [HttpPost("{id}/accept")]
    [Authorize(Roles = "client")]
    public async Task<IActionResult> Accept(string id, CancellationToken cancellationToken)
    {
        if (!Request.Headers.TryGetValue("Idempotency-Key", out var header)
            || string.IsNullOrWhiteSpace(header.ToString())
            || header.ToString().Length > 128)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Idempotency-Key es obligatorio y debe tener máximo 128 caracteres.");
        }

        var key = header.ToString().Trim();
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId) || !Guid.TryParse(id, out var parsedId)) return NotFound();

        var quote = await quotes.FindVisibleAsync(parsedId.ToString("D"), userId, [], cancellationToken);
        if (quote is null || quote.ClientId != userId) return NotFound();

        if (quote.Status == "accepted")
        {
            return string.Equals(quote.AcceptanceIdempotencyKey, key, StringComparison.Ordinal)
                ? Ok(QuoteView.From(quote))
                : Conflict();
        }

        if (quote.Status != "answered" || IsExpired(quote)) return Conflict();

        var accepted = await quotes.AcceptAsync(Transition(quote, "accepted"), "answered", key, cancellationToken);
        if (accepted is not null) return Ok(QuoteView.From(accepted));

        // Un reintento concurrente con la misma clave recibe la misma respuesta de éxito.
        var current = await quotes.FindVisibleAsync(parsedId.ToString("D"), userId, [], cancellationToken);
        return current?.Status == "accepted" && string.Equals(current.AcceptanceIdempotencyKey, key, StringComparison.Ordinal)
            ? Ok(QuoteView.From(current))
            : Conflict();
    }

    [HttpPost("{id}/reject")]
    [Authorize(Roles = "client")]
    public Task<IActionResult> Reject(string id, CancellationToken cancellationToken) => Decide(id, "rejected", cancellationToken);

    private async Task<IActionResult> Decide(string id, string status, CancellationToken cancellationToken, params string[] allowedStatuses)
    {
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId) || !Guid.TryParse(id, out var parsedId)) return NotFound();
        var quote = await quotes.FindVisibleAsync(parsedId.ToString("D"), userId, [], cancellationToken);
        if (quote is null || quote.ClientId != userId) return NotFound();
        if (IsExpired(quote)) return Conflict();
        var expectedStatus = allowedStatuses.Length == 0 ? "answered" : allowedStatuses.FirstOrDefault(value => value == quote.Status);
        if (expectedStatus is null) return Conflict();
        var updated = await quotes.UpdateAsync(Transition(quote, status), expectedStatus, cancellationToken);
        return updated is null ? Conflict() : Ok(QuoteView.From(updated));
    }

    private static Quote Transition(Quote quote, string status, QuoteResponse? response = null) => new()
    {
        Id = quote.Id,
        ClientId = quote.ClientId,
        ClientName = quote.ClientName,
        TargetType = quote.TargetType,
        TargetId = quote.TargetId,
        TargetName = quote.TargetName,
        EventId = quote.EventId,
        EventType = quote.EventType,
        EventDate = quote.EventDate,
        Guests = quote.Guests,
        RequestedServices = quote.RequestedServices,
        Message = quote.Message,
        Response = response ?? quote.Response,
        Status = status,
        AcceptanceIdempotencyKey = quote.AcceptanceIdempotencyKey,
        CreatedAt = quote.CreatedAt,
        UpdatedAt = DateTime.UtcNow
    };

    private bool IsExpired(Quote quote)
    {
        if (DateOnly.TryParseExact(quote.EventDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var eventDate)
            && eventDate < QuotesExpireHandler.MexicoCityToday(clock.UtcNow))
        {
            return true;
        }

        return quote.Status == "answered"
            && clock.UtcNow >= (quote.Response?.ValidUntil ?? quote.UpdatedAt.AddDays(15));
    }

    private Dictionary<string, string[]> ValidateCreate(CreateQuoteRequest request, out DateOnly eventDate)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        eventDate = default;
        if (string.IsNullOrWhiteSpace(request.Target?.Id) || !Guid.TryParse(request.Target.Id, out _))
        {
            errors["target.id"] = ["El destino debe ser un identificador válido."];
        }
        if (string.IsNullOrWhiteSpace(request.Target?.Type) || !new[] { "venue", "provider" }.Contains(request.Target.Type, StringComparer.OrdinalIgnoreCase))
        {
            errors["target.type"] = ["El destino debe ser un salón o proveedor publicado."];
        }
        if (string.IsNullOrWhiteSpace(request.EventType) || !AllowedEventTypes.Contains(request.EventType, StringComparer.Ordinal))
        {
            errors["eventType"] = ["El tipo de evento no es válido."];
        }
        if (request.Guests < 1)
        {
            errors["guests"] = ["Debe haber al menos un invitado."];
        }
        if (!DateOnly.TryParseExact(request.EventDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out eventDate))
        {
            errors["eventDate"] = ["La fecha debe usar el formato yyyy-MM-dd."];
        }
        else if (eventDate < DateOnly.FromDateTime(clock.UtcNow))
        {
            errors["eventDate"] = ["La fecha del evento no puede estar en el pasado."];
        }
        if (request.EventId is not null && !Guid.TryParse(request.EventId, out _))
        {
            errors["eventId"] = ["El evento debe ser un identificador válido."];
        }
        if (request.RequestedServices is not null && request.RequestedServices.Any(service => string.IsNullOrWhiteSpace(service) || service.Length > 100))
        {
            errors["requestedServices"] = ["Cada servicio debe tener entre 1 y 100 caracteres."];
        }
        if (request.Message is not null && request.Message.Length > 2000)
        {
            errors["message"] = ["El mensaje no puede superar 2000 caracteres."];
        }
        TextModeration.Check(errors, "message", request.Message);
        if (request.RequestedServices is not null && request.RequestedServices.Any(TextModeration.IsOffensive))
        {
            TextModeration.Check(errors, "requestedServices", string.Join(' ', request.RequestedServices));
        }

        return errors;
    }

    private ObjectResult ValidationProblem(Dictionary<string, string[]> errors)
    {
        var problem = new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "La solicitud de cotización es inválida.",
            Instance = Request.Path
        };
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status400BadRequest,
            ContentTypes = ["application/problem+json"]
        };
    }

    private Task<VirGo.Domain.Auth.User?> GetCurrentUser(CancellationToken cancellationToken) =>
        users.FindByIdAsync(User.FindFirstValue("sub")!, cancellationToken);

    private static readonly string[] AllowedEventTypes = ["Boda", "XV años", "Cumpleaños", "Corporativo", "Otro"];
}
