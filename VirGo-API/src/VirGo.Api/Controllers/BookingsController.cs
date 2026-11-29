using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VirGo.Application.Auth;
using VirGo.Application.Marketplace;
using VirGo.Api.Dto;
using VirGo.Api.Paging;
using VirGo.Application.Common;
using VirGo.Domain.Marketplace;

namespace VirGo.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/bookings")]
public sealed class BookingsController(BookingHandler handler, IUserRepository users, IBookingRepository bookings, IVenueRepository venues) : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = "client")]
    public async Task<IActionResult> Create(CreateBookingRequest request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirst("sub")?.Value;
        var user = string.IsNullOrWhiteSpace(userId) ? null : await users.FindByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            return Unauthorized();
        }

        if (!Request.Headers.TryGetValue("Idempotency-Key", out var idempotencyKey)
            || string.IsNullOrWhiteSpace(idempotencyKey.ToString())
            || idempotencyKey.ToString().Length > 100)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Idempotency-Key es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(request.VenueId)
            || !Guid.TryParse(request.VenueId, out _)
            || string.IsNullOrWhiteSpace(request.Date)
            || !DateOnly.TryParseExact(request.Date, "yyyy-MM-dd", out _)
            || request.QuoteId is not null && !Guid.TryParse(request.QuoteId, out _)
            || request.EventId is not null && !Guid.TryParse(request.EventId, out _)
            || request.Hours < 1)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "La solicitud de reservación es inválida.");
        }

        var result = await handler.HandleAsync(new CreateBookingCommand(
            user.Id,
            idempotencyKey.ToString().Trim(),
            user.Name,
            request.QuoteId,
            request.EventId,
            request.VenueId,
            request.Date,
            request.Hours,
            request.Deposit,
            HttpContext.Items["X-Correlation-Id"] as string), cancellationToken);
        if (result.InvalidInput)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "La solicitud de reservación es inválida.");
        }

        return result.Booking is null
            ? NotFound()
            : Created($"/api/v1/bookings/{result.Booking.Id}", BookingResponse.From(result.Booking));
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken cancellationToken)
    {
        var userId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var pageErrors = PageQuery.TryCreate(page, pageSize, out var pageRequest);
        if (pageErrors.Count > 0) return ValidationProblem(pageErrors);
        var ownedVenues = await venues.ListOwnedAsync(userId, cancellationToken);
        var paged = PagedList.From(await bookings.ListVisibleAsync(userId, ownedVenues.Select(venue => venue.Id).ToArray(), pageRequest, cancellationToken), pageRequest);
        return Ok(new { data = paged.Items.Select(BookingResponse.From), page = PageQuery.Meta(paged) });
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Get(string id, CancellationToken cancellationToken)
    {
        var userId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId) || !Guid.TryParse(id, out var parsedId)) return NotFound();
        var ownedVenues = await venues.ListOwnedAsync(userId, cancellationToken);
        var booking = await bookings.FindVisibleAsync(parsedId.ToString("D"), userId, ownedVenues.Select(venue => venue.Id).ToArray(), cancellationToken);
        return booking is null ? NotFound() : Ok(BookingResponse.From(booking));
    }

    [HttpGet("by-folio/{folio}")]
    public async Task<IActionResult> GetByFolio(string folio, CancellationToken cancellationToken)
    {
        var userId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(folio) || folio.Length > 32) return NotFound();
        var ownedVenues = await venues.ListOwnedAsync(userId, cancellationToken);
        var booking = await bookings.FindByFolioVisibleAsync(folio, userId, ownedVenues.Select(venue => venue.Id).ToArray(), cancellationToken);
        return booking is null ? NotFound() : Ok(BookingResponse.From(booking));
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
