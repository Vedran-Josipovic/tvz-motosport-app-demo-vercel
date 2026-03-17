using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MotorsportPlatform.Api.Modules.Entries.Application;
using MotorsportPlatform.Api.Modules.Entries.Domain;
using System.Security.Claims;
using System.Text;

namespace MotorsportPlatform.Api.Modules.Entries.Api;

[ApiController]
public class RegistrationsController : ControllerBase
{
    private readonly RegistrationService _registrations;

    public RegistrationsController(RegistrationService registrations) => _registrations = registrations;

    [HttpPost("api/v1/events/{eventId:guid}/registrations")]
    [Authorize(Roles = "participant")]
    public async Task<IActionResult> Submit(Guid eventId, [FromBody] SubmitRegistrationDto dto, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        var req = new SubmitRegistrationRequest(
            dto.EventClassId, dto.VehicleMake, dto.VehicleModel,
            dto.VehicleYear, dto.EngineCc, dto.DriveConfig, dto.CustomFieldValues);
        var reg = await _registrations.SubmitAsync(eventId, userId, req, ct);
        return StatusCode(201, MapRegistration(reg));
    }

    [HttpGet("api/v1/events/{eventId:guid}/registrations")]
    [Authorize(Roles = "organiser")]
    public async Task<IActionResult> GetEventRegistrations(
        Guid eventId,
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int limit = 50,
        CancellationToken ct = default)
    {
        var userId = GetCurrentUserId();
        var (items, counts, total) = await _registrations.GetEventRegistrationsAsync(eventId, userId, status, page, limit, ct);

        return Ok(new
        {
            items = items.Select(MapRegistration),
            counts = new { counts.Pending, counts.Confirmed, counts.Waitlisted, counts.Rejected, counts.Withdrawn },
            total,
            page,
            limit
        });
    }

    [HttpGet("api/v1/registrations/{id:guid}")]
    [Authorize]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        var reg = await _registrations.GetByPublicIdAsync(id, userId, ct);
        if (reg == null) return NotFound(new { code = "NOT_FOUND", message = "Registration not found" });
        return Ok(MapRegistration(reg));
    }

    [HttpPatch("api/v1/registrations/{id:guid}")]
    [Authorize(Roles = "organiser")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateRegistrationDto dto, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        var reg = await _registrations.UpdateRegistrationAsync(id, userId, dto.Status, dto.EventClassId, dto.StartNumber, ct);
        return Ok(MapRegistration(reg));
    }

    [HttpPost("api/v1/registrations/{id:guid}/withdraw")]
    [Authorize(Roles = "participant")]
    public async Task<IActionResult> Withdraw(Guid id, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        var reg = await _registrations.WithdrawAsync(id, userId, ct);
        return Ok(new { status = "withdrawn" });
    }

    [HttpGet("api/v1/events/{eventId:guid}/registrations/export")]
    [Authorize(Roles = "organiser")]
    public async Task<IActionResult> ExportCsv(Guid eventId, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        var csv = await _registrations.ExportCsvAsync(eventId, userId, ct);
        var bytes = Encoding.UTF8.GetBytes(csv);
        return File(bytes, "text/csv", $"entries-{eventId}-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    private Guid GetCurrentUserId()
    {
        var sub = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst("sub")?.Value
            ?? throw new UnauthorizedAccessException();
        return Guid.Parse(sub);
    }

    private static object MapRegistration(Registration r) => new
    {
        id = r.PublicId,
        eventId = r.Event?.PublicId,
        status = r.Status.ToString().ToLower(),
        startNumber = r.StartNumber,
        vehicleMake = r.VehicleMake,
        vehicleModel = r.VehicleModel,
        vehicleYear = r.VehicleYear,
        engineCc = r.EngineCc,
        driveConfig = r.DriveConfig,
        submittedAt = r.SubmittedAt,
        statusChangedAt = r.StatusChangedAt,
        participant = r.User == null ? null : new
        {
            id = r.User.PublicId,
            displayName = r.User.DisplayName
        },
        eventClass = r.EventClass == null ? null : new
        {
            id = r.EventClass.Id,
            name = r.EventClass.Name
        }
    };
}

public record SubmitRegistrationDto(
    long EventClassId,
    string VehicleMake,
    string VehicleModel,
    short VehicleYear,
    int EngineCc,
    string DriveConfig,
    Dictionary<string, object>? CustomFieldValues = null
);

public record UpdateRegistrationDto(
    string? Status = null,
    long? EventClassId = null,
    int? StartNumber = null
);
