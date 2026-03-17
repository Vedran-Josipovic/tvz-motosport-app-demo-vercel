using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MotorsportPlatform.Api.Modules.Results.Application;
using System.Security.Claims;

namespace MotorsportPlatform.Api.Modules.Results.Api;

[ApiController]
[Route("api/v1/events/{eventId:guid}/results")]
public class ResultsController : ControllerBase
{
    private readonly ResultsService _results;

    public ResultsController(ResultsService results) => _results = results;

    [HttpGet]
    public async Task<IActionResult> Get(Guid eventId, CancellationToken ct)
    {
        var result = await _results.GetResultsAsync(eventId, ct);
        return Ok(result);
    }

    [HttpGet("draft")]
    [Authorize(Roles = "organiser")]
    public async Task<IActionResult> GetDraft(Guid eventId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        var result = await _results.GetDraftResultsAsync(eventId, userId, ct);
        return Ok(result);
    }

    [HttpPut]
    [Authorize(Roles = "organiser")]
    public async Task<IActionResult> Save(Guid eventId, [FromBody] SaveResultsDto dto, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        var req = new SaveResultsRequest(
            dto.ResultType,
            dto.Rows.Select(r => new ResultRowRequest(r.RegistrationId, r.Flag, r.TimeMs, r.Score)).ToList()
        );
        var result = await _results.SaveResultsAsync(eventId, userId, req, ct);
        return Ok(result);
    }

    [HttpPost("publish")]
    [Authorize(Roles = "organiser")]
    public async Task<IActionResult> Publish(Guid eventId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        var result = await _results.PublishResultsAsync(eventId, userId, ct);
        return Ok(result);
    }

    private Guid GetCurrentUserId()
    {
        var sub = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst("sub")?.Value
            ?? throw new UnauthorizedAccessException();
        return Guid.Parse(sub);
    }
}

public record ResultRowDto(Guid RegistrationId, string Flag, int? TimeMs = null, decimal? Score = null);
public record SaveResultsDto(string ResultType, List<ResultRowDto> Rows);
