using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VirGo.Api.Paging;
using VirGo.Application.Abstractions;
using VirGo.Application.Auth;
using VirGo.Application.Common;
using VirGo.Application.Moderation;
using VirGo.Application.Providers;
using VirGo.Domain.Providers;

namespace VirGo.Api.Controllers;

// Proveedores (specs 034–041): catálogo público, perfil propio y agenda del rol provider.
// Un perfil ajeno, en borrador o con id inválido responde 404 para no revelar que existe.
[ApiController]
[Route("api/v1/providers")]
public sealed class ProvidersController(IProviderRepository providers, IGigRepository gigs, IReviewReader reviews, IUserRepository users, IClock clock) : ControllerBase
{
    private const int MaxItems = 20;
    private const decimal MaxAmount = 100_000_000m;

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> List(
        [FromQuery] string? category,
        [FromQuery] string? zone,
        [FromQuery] decimal? minPrice,
        [FromQuery] decimal? maxPrice,
        [FromQuery] double? rating,
        [FromQuery] string? q,
        [FromQuery] int? page,
        [FromQuery] int? pageSize,
        CancellationToken cancellationToken)
    {
        var errors = PageQuery.TryCreate(page, pageSize, out var pageRequest);
        if (category is not null && !ProviderCatalog.Categories.Contains(category, StringComparer.Ordinal)) errors["category"] = ["category no es válida."];
        if (zone is { Length: > 50 }) errors["zone"] = ["zone admite como máximo 50 caracteres."];
        if (minPrice is < 0 or > MaxAmount) errors["minPrice"] = ["minPrice debe estar entre 0 y 100,000,000."];
        if (maxPrice is < 0 or > MaxAmount) errors["maxPrice"] = ["maxPrice debe estar entre 0 y 100,000,000."];
        if (minPrice is not null && maxPrice is not null && minPrice > maxPrice) errors["maxPrice"] = ["maxPrice debe ser mayor o igual que minPrice."];
        if (rating is < 0 or > 5 || rating is { } r && double.IsNaN(r)) errors["rating"] = ["rating debe estar entre 0 y 5."];
        var query = q?.Trim();
        if (query is { Length: > 100 }) errors["q"] = ["q admite como máximo 100 caracteres."];
        if (errors.Count > 0) return ValidationProblem(errors);

        var filter = new ProviderFilter(category, zone, minPrice, maxPrice, rating, string.IsNullOrEmpty(query) ? null : query);
        var paged = PagedList.From(await providers.ListPublishedAsync(filter, pageRequest, cancellationToken), pageRequest);
        return Ok(new { data = paged.Items.Select(ToResponse), page = PageQuery.Meta(paged) });
    }

    [HttpGet("{id}")]
    [AllowAnonymous]
    public async Task<IActionResult> Detail(string id, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(id, out var parsed)) return NotFound();
        var provider = await providers.FindPublishedAsync(parsed.ToString("D"), cancellationToken);
        return provider is null ? NotFound() : Ok(ToResponse(provider));
    }

    [HttpGet("{id}/reviews")]
    [AllowAnonymous]
    public async Task<IActionResult> Reviews(string id, [FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(id, out var parsed)) return NotFound();
        var pageErrors = PageQuery.TryCreate(page, pageSize, out var pageRequest);
        if (pageErrors.Count > 0) return ValidationProblem(pageErrors);
        var provider = await providers.FindPublishedAsync(parsed.ToString("D"), cancellationToken);
        if (provider is null) return NotFound();

        var paged = PagedList.From(await reviews.ListAsync("provider", provider.Id, pageRequest, cancellationToken), pageRequest);
        var viewerId = CurrentUserId();
        return Ok(new
        {
            rating = provider.RatingAverage,
            count = provider.RatingCount,
            data = paged.Items.Select(review => new
            {
                id = review.Id,
                authorName = review.AuthorName,
                stars = review.Stars,
                text = review.Text,
                createdAt = review.CreatedAt,
                reply = review.ReplyText is null ? null : new { text = review.ReplyText, at = review.ReplyAt },
                mine = viewerId is not null && review.AuthorId == viewerId
            }),
            page = PageQuery.Meta(paged)
        });
    }

    [HttpGet("me")]
    [Authorize(Roles = "provider")]
    public async Task<IActionResult> Mine(CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        var provider = await providers.FindByUserAsync(userId, cancellationToken);
        return provider is null ? NotFound() : Ok(ToResponse(provider));
    }

    [HttpPost]
    [Authorize(Roles = "provider")]
    public async Task<IActionResult> Create(ProviderRequest? request, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        var errors = Validate(request, creating: true);
        if (errors.Count > 0) return ValidationProblem(errors);
        if (await providers.FindByUserAsync(userId, cancellationToken) is not null) return AlreadyExists();

        var now = clock.UtcNow;
        var provider = new Provider
        {
            Id = Guid.NewGuid().ToString("D"),
            UserId = userId,
            BusinessName = request!.BusinessName!.Trim(),
            Category = request.Category!,
            Description = request.Description!.Trim(),
            Pricing = request.Pricing!,
            ResponseTime = request.ResponseTime?.Trim() is { Length: > 0 } responseTime ? responseTime : "Menos de 24 h",
            Zones = Zones(request.Zones) ?? [],
            Packages = Packages(request.Packages) ?? [],
            Gallery = Gallery(request.Gallery) ?? [],
            Status = "draft",
            CreatedAt = now,
            UpdatedAt = now
        };
        if (!await providers.CreateAsync(provider, cancellationToken)) return AlreadyExists();
        // RF-04 de 037: el usuario apunta a su perfil de proveedor.
        await users.SetProviderIdAsync(provider.UserId, provider.Id, cancellationToken);
        return Created("/api/v1/providers/me", ToResponse(provider));
    }

    [HttpPatch("me")]
    [Authorize(Roles = "provider")]
    public async Task<IActionResult> Update(ProviderRequest? request, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        var current = await providers.FindByUserAsync(userId, cancellationToken);
        if (current is null) return NotFound();
        var errors = Validate(request, creating: false);
        if (errors.Count > 0) return ValidationProblem(errors);

        var updated = new Provider
        {
            Id = current.Id,
            UserId = current.UserId,
            BusinessName = request!.BusinessName?.Trim() ?? current.BusinessName,
            Category = request.Category ?? current.Category,
            Description = request.Description?.Trim() ?? current.Description,
            Pricing = request.Pricing ?? current.Pricing,
            ResponseTime = request.ResponseTime?.Trim() ?? current.ResponseTime,
            Zones = Zones(request.Zones) ?? current.Zones,
            Packages = Packages(request.Packages) ?? current.Packages,
            Gallery = Gallery(request.Gallery) ?? current.Gallery,
            RatingAverage = current.RatingAverage,
            RatingCount = current.RatingCount,
            Status = request.Status ?? current.Status,
            CreatedAt = current.CreatedAt,
            UpdatedAt = clock.UtcNow
        };
        await providers.UpdateAsync(updated, cancellationToken);
        return Ok(ToResponse(updated));
    }

    [HttpGet("me/gigs")]
    [Authorize(Roles = "provider")]
    public async Task<IActionResult> Gigs([FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        var pageErrors = PageQuery.TryCreate(page, pageSize, out var pageRequest);
        if (pageErrors.Count > 0) return ValidationProblem(pageErrors);
        var provider = await providers.FindByUserAsync(userId, cancellationToken);
        // Sin perfil todavía no hay agenda: lista vacía para que la app no muestre un error.
        if (provider is null) return Ok(new { data = Array.Empty<object>(), page = new { number = pageRequest.Number, size = pageRequest.Size, hasMore = false } });

        var paged = PagedList.From(await gigs.ListAsync(provider.Id, pageRequest, cancellationToken), pageRequest);
        return Ok(new { data = paged.Items.Select(gig => ToResponse(gig, null)), page = PageQuery.Meta(paged) });
    }

    [HttpPost("me/gigs")]
    [Authorize(Roles = "provider")]
    public async Task<IActionResult> CreateGig(GigRequest? request, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        var errors = Validate(request, creating: true);
        if (errors.Count > 0) return ValidationProblem(errors);
        var provider = await providers.FindByUserAsync(userId, cancellationToken);
        if (provider is null) return Problem(statusCode: StatusCodes.Status404NotFound, title: "Primero crea tu perfil de proveedor.");

        var gig = new Gig
        {
            Id = Guid.NewGuid().ToString("D"),
            ProviderId = provider.Id,
            EventName = request!.EventName!.Trim(),
            ClientName = request.ClientName!.Trim(),
            Place = request.Place!.Trim(),
            Date = request.Date!,
            Start = request.Start!,
            End = request.End!,
            Amount = request.Amount,
            QuoteId = request.QuoteId is null ? null : Guid.Parse(request.QuoteId).ToString("D")
        };
        await gigs.AddAsync(gig, cancellationToken);
        return Created($"/api/v1/providers/me/gigs/{gig.Id}", ToResponse(gig, await OverlapsAsync(gig, cancellationToken)));
    }

    [HttpPatch("me/gigs/{id}")]
    [Authorize(Roles = "provider")]
    public async Task<IActionResult> UpdateGig(string id, GigRequest? request, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        if (!Guid.TryParse(id, out var parsed)) return NotFound();
        var provider = await providers.FindByUserAsync(userId, cancellationToken);
        if (provider is null) return NotFound();
        var current = await gigs.FindAsync(parsed.ToString("D"), provider.Id, cancellationToken);
        if (current is null) return NotFound();
        var errors = Validate(request, creating: false);
        if (errors.Count > 0) return ValidationProblem(errors);

        var updated = new Gig
        {
            Id = current.Id,
            ProviderId = current.ProviderId,
            EventName = request!.EventName?.Trim() ?? current.EventName,
            ClientName = request.ClientName?.Trim() ?? current.ClientName,
            Place = request.Place?.Trim() ?? current.Place,
            Date = request.Date ?? current.Date,
            Start = request.Start ?? current.Start,
            End = request.End ?? current.End,
            Amount = request.Amount ?? current.Amount,
            QuoteId = request.QuoteId is null ? current.QuoteId : Guid.Parse(request.QuoteId).ToString("D")
        };
        if (updated.Start == updated.End) return ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal) { ["end"] = ["end debe ser distinto de start."] });
        await gigs.UpdateAsync(updated, cancellationToken);
        return Ok(ToResponse(updated, await OverlapsAsync(updated, cancellationToken)));
    }

    // `042`: solo se borran servicios capturados a mano; los que vienen de una cotización aceptada se cancelan desde ahí.
    [HttpDelete("me/gigs/{id}")]
    [Authorize(Roles = "provider")]
    public async Task<IActionResult> DeleteGig(string id, CancellationToken cancellationToken)
    {
        var userId = CurrentUserId();
        if (userId is null) return Unauthorized();
        if (!Guid.TryParse(id, out var parsed)) return NotFound();
        var provider = await providers.FindByUserAsync(userId, cancellationToken);
        if (provider is null) return NotFound();
        var current = await gigs.FindAsync(parsed.ToString("D"), provider.Id, cancellationToken);
        if (current is null) return NotFound();
        if (current.QuoteId is not null)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Este servicio viene de una cotización aceptada.");
        }
        return await gigs.DeleteAsync(current.Id, provider.Id, cancellationToken) ? NoContent() : NotFound();
    }

    // RF-03 de 040 y 041: avisa si el servicio se empalma con otro del mismo día (no lo impide).
    private async Task<string[]> OverlapsAsync(Gig gig, CancellationToken cancellationToken)
    {
        // Se revisan el día anterior y el siguiente: un servicio nocturno puede empalmarse con otro de la madrugada.
        var day = DateOnly.ParseExact(gig.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var nearby = await gigs.ListBetweenAsync(
            gig.ProviderId,
            day.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            day.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            cancellationToken);
        var (start, end) = Range(gig, day);
        return nearby.Where(other => other.Id != gig.Id)
            .Where(other =>
            {
                var (otherStart, otherEnd) = Range(other, day);
                return start < otherEnd && otherStart < end;
            })
            .Select(other => other.Id)
            .ToArray();
    }

    // Minutos contados desde la medianoche de <paramref name="reference"/>. Un servicio que termina antes de empezar cruza la medianoche.
    internal static (int Start, int End) Range(Gig gig, DateOnly reference)
    {
        var offset = (DateOnly.ParseExact(gig.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture).DayNumber - reference.DayNumber) * 24 * 60;
        var start = Minutes(gig.Start);
        var end = Minutes(gig.End);
        return (offset + start, offset + (end <= start ? end + (24 * 60) : end));
    }

    private static int Minutes(string time)
    {
        var parsed = TimeOnly.ParseExact(time, "HH:mm", CultureInfo.InvariantCulture);
        return (parsed.Hour * 60) + parsed.Minute;
    }

    private static Dictionary<string, string[]> Validate(ProviderRequest? request, bool creating)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (request is null)
        {
            errors["body"] = ["El cuerpo es obligatorio."];
            return errors;
        }

        Text(errors, "businessName", request.BusinessName, 1, 100, creating);
        Text(errors, "description", request.Description, 20, 2000, creating);
        Text(errors, "responseTime", request.ResponseTime, 1, 50, required: false);
        if (request.Category is null ? creating : !ProviderCatalog.Categories.Contains(request.Category, StringComparer.Ordinal))
        {
            errors["category"] = [$"category debe ser {string.Join(", ", ProviderCatalog.Categories)}."];
        }

        if (request.Pricing is null ? creating : !ProviderCatalog.Pricing.Contains(request.Pricing, StringComparer.Ordinal))
        {
            errors["pricing"] = ["pricing debe ser per_person o per_event."];
        }

        if (!creating && request.Status is not null && !ProviderCatalog.Statuses.Contains(request.Status, StringComparer.Ordinal))
        {
            errors["status"] = ["status debe ser draft o published."];
        }

        if (request.Zones is { } zones && (zones.Count > MaxItems || zones.Any(zone => string.IsNullOrWhiteSpace(zone) || zone.Trim().Length > 50)))
        {
            errors["zones"] = [$"zones admite hasta {MaxItems} zonas de 1 a 50 caracteres."];
        }

        if (request.Packages is { } packages)
        {
            if (packages.Count > MaxItems || packages.Any(package => package is null)) errors["packages"] = [$"packages admite hasta {MaxItems} paquetes."];
            else
            {
                for (var index = 0; index < packages.Count; index++)
                {
                    var package = packages[index]!;
                    Text(errors, $"packages[{index}].name", package.Name, 1, 100, required: true);
                    Text(errors, $"packages[{index}].includes", package.Includes, 0, 200, required: false);
                    if (package.Id is { Length: > 36 }) errors[$"packages[{index}].id"] = ["id admite como máximo 36 caracteres."];
                    if (package.Price is null or < 0 or > MaxAmount) errors[$"packages[{index}].price"] = ["price debe estar entre 0 y 100,000,000."];
                }
            }
        }

        if (request.Gallery is { } gallery)
        {
            if (gallery.Count > MaxItems || gallery.Any(photo => photo is null)) errors["gallery"] = [$"gallery admite hasta {MaxItems} fotos."];
            else
            {
                for (var index = 0; index < gallery.Count; index++)
                {
                    var photo = gallery[index]!;
                    if (photo.Url is not { Length: > 0 and <= 500 } url || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                    {
                        errors[$"gallery[{index}].url"] = ["url debe ser una dirección https de hasta 500 caracteres."];
                    }

                    if (photo.Order is null or < 0 or > 1000) errors[$"gallery[{index}].order"] = ["order debe estar entre 0 y 1000."];
                }
            }
        }

        return errors;
    }

    private static Dictionary<string, string[]> Validate(GigRequest? request, bool creating)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (request is null)
        {
            errors["body"] = ["El cuerpo es obligatorio."];
            return errors;
        }

        Text(errors, "eventName", request.EventName, 1, 100, creating);
        Text(errors, "clientName", request.ClientName, 1, 100, creating);
        Text(errors, "place", request.Place, 1, 200, creating);
        if (request.Date is null ? creating : !DateOnly.TryParseExact(request.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            errors["date"] = ["date debe tener el formato AAAA-MM-DD."];
        }

        foreach (var (field, value) in new[] { ("start", request.Start), ("end", request.End) })
        {
            if (value is null ? creating : !TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            {
                errors[field] = [$"{field} debe tener el formato HH:mm."];
            }
        }

        if (creating && request.Start is not null && request.Start == request.End) errors["end"] = ["end debe ser distinto de start."];
        if (request.Amount is < 0 or > MaxAmount) errors["amount"] = ["amount debe estar entre 0 y 100,000,000."];
        if (request.QuoteId is not null && !Guid.TryParse(request.QuoteId, out _)) errors["quoteId"] = ["quoteId debe ser un UUID válido."];
        return errors;
    }

    private static void Text(Dictionary<string, string[]> errors, string field, string? value, int min, int max, bool required)
    {
        if (value is null)
        {
            if (required) errors[field] = [$"{field} es obligatorio."];
            return;
        }

        var trimmed = value.Trim();
        if (trimmed.Length < min || trimmed.Length > max || (required && trimmed.Length == 0))
        {
            errors[field] = [$"{field} debe tener entre {Math.Max(min, 1)} y {max} caracteres."];
            return;
        }

        TextModeration.Check(errors, field, trimmed);
    }

    private static string[]? Zones(IReadOnlyList<string?>? zones) => zones?.Select(zone => zone!.Trim()).Distinct(StringComparer.Ordinal).ToArray();

    private static ProviderPackage[]? Packages(IReadOnlyList<PackageRequest?>? packages) =>
        packages?.Select(package => new ProviderPackage(
            string.IsNullOrWhiteSpace(package!.Id) ? Guid.NewGuid().ToString("D") : package.Id.Trim(),
            package.Name!.Trim(),
            Math.Round(package.Price!.Value, 2),
            package.Includes?.Trim() ?? string.Empty)).ToArray();

    private static ProviderPhoto[]? Gallery(IReadOnlyList<PhotoRequest?>? gallery) =>
        gallery?.Select(photo => new ProviderPhoto(photo!.Url!, photo.Order!.Value)).OrderBy(photo => photo.Order).ToArray();

    private static object ToResponse(Provider provider) => new
    {
        id = provider.Id,
        businessName = provider.BusinessName,
        category = provider.Category,
        description = provider.Description,
        pricing = provider.Pricing,
        responseTime = provider.ResponseTime,
        coverUrl = provider.CoverUrl,
        packages = provider.Packages.Select(package => new { id = package.Id, name = package.Name, price = package.Price, includes = package.Includes }),
        gallery = provider.Gallery.Select(photo => new { url = photo.Url, order = photo.Order }),
        zones = provider.Zones,
        status = provider.Status,
        rating = new { average = provider.RatingAverage, count = provider.RatingCount }
    };

    private static object ToResponse(Gig gig, string[]? overlaps) => new
    {
        id = gig.Id,
        eventName = gig.EventName,
        clientName = gig.ClientName,
        place = gig.Place,
        date = gig.Date,
        start = gig.Start,
        end = gig.End,
        amount = gig.Amount,
        quoteId = gig.QuoteId,
        overlaps = overlaps ?? []
    };

    private ObjectResult AlreadyExists() =>
        Problem(statusCode: StatusCodes.Status409Conflict, title: "Ya tienes un perfil de proveedor.");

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

public sealed record ProviderRequest(
    string? BusinessName,
    string? Category,
    string? Description,
    string? Pricing,
    string? ResponseTime,
    IReadOnlyList<PackageRequest?>? Packages,
    IReadOnlyList<string?>? Zones,
    IReadOnlyList<PhotoRequest?>? Gallery,
    string? Status);

public sealed record PackageRequest(string? Id, string? Name, decimal? Price, string? Includes);

public sealed record PhotoRequest(string? Url, int? Order);

public sealed record GigRequest(string? EventName, string? ClientName, string? Place, string? Date, string? Start, string? End, decimal? Amount, string? QuoteId);
