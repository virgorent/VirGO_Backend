using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VirGo.Api.Dto;
using VirGo.Api.Paging;
using VirGo.Application.Abstractions;
using VirGo.Application.Common;
using VirGo.Application.Jobs;

namespace VirGo.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/notices")]
public sealed class NoticesController(INoticeRepository notices, IClock clock) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var errors = PageQuery.TryCreate(page, pageSize, out var request);
        if (errors.Count > 0) return ValidationProblem(errors);

        var result = PagedList.From(await notices.ListAsync(userId, request, cancellationToken), request);
        return Ok(new { data = result.Items.Select(NoticeResponse.From), page = PageQuery.Meta(result) });
    }

    [HttpPatch("{id}/read")]
    public async Task<IActionResult> MarkRead(string id, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId) || !Guid.TryParse(id, out var noticeGuid))
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "El aviso no existe.");
        }

        var notice = await notices.MarkReadAsync(userId, noticeGuid.ToString("D"), clock.UtcNow, cancellationToken);
        return notice is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "El aviso no existe.")
            : Ok(NoticeResponse.From(notice));
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        var updatedCount = await notices.MarkAllReadAsync(userId, clock.UtcNow, cancellationToken);
        return Ok(new { updatedCount });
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
