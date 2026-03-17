using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MotorsportPlatform.Api.Modules.Events.Application;
using MotorsportPlatform.Api.Modules.Events.Domain;
using MotorsportPlatform.Api.Modules.Entries.Application;
using System.Security.Claims;

namespace MotorsportPlatform.Api.Modules.Events.Api;

[ApiController]
[Route("api/v1/events")]
public class EventsController : ControllerBase
{
    private readonly EventService _events;
    private readonly RegistrationService _registrations;

    public EventsController(EventService events, RegistrationService registrations)
    {
        _events = events;
        _registrations = registrations;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? status,
        [FromQuery] string? eventType,
        [FromQuery] DateTimeOffset? dateFrom,
        [FromQuery] DateTimeOffset? dateTo,
        [FromQuery] string? location,
        [FromQuery] int page = 1,
        [FromQuery] int limit = 20,
        CancellationToken ct = default)
    {
        var query = new EventListQuery(status, eventType, dateFrom, dateTo, location, page, limit);
        var (items, total) = await _events.ListPublicAsync(query, ct);

        return Ok(new
        {
            items = items.Select(MapSummary),
            total,
            page,
            limit,
            totalPages = (int)Math.Ceiling(total / (double)limit)
        });
    }

    [HttpGet("my")]
    [Authorize]
    public async Task<IActionResult> MyEvents(
        [FromQuery] int page = 1,
        [FromQuery] int limit = 20,
        CancellationToken ct = default)
    {
        var userId = GetCurrentUserId();
        var (items, total) = await _events.ListOrganizerAsync(userId, page, limit, ct);

        return Ok(new
        {
            items = items.Select(MapSummary),
            total,
            page,
            limit,
            totalPages = (int)Math.Ceiling(total / (double)limit)
        });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var ev = await _events.GetPublicByPublicIdAsync(id, ct);
        if (ev == null) return NotFound(new { code = "EVENT_NOT_FOUND", message = "Event not found" });

        List<object>? entryList = null;
        if (ev.EntryListVisible)
        {
            var entries = await _registrations.GetConfirmedEntriesAsync(ev.Id, ct);
            entryList = entries.Select(r => (object)new
            {
                id = r.PublicId,
                displayName = r.User.DisplayName,
                startNumber = r.StartNumber,
                className = r.EventClass.Name,
                vehicleMake = r.VehicleMake,
                vehicleModel = r.VehicleModel,
                vehicleYear = r.VehicleYear
            }).ToList();
        }

        return Ok(MapDetail(ev, entryList));
    }

    [HttpGet("{id:guid}/organiser")]
    [Authorize(Roles = "organiser")]
    public async Task<IActionResult> GetOrganiserView(Guid id, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        var ev = await _events.GetOrganizerEventAsync(id, userId, ct);
        if (ev == null) return NotFound(new { code = "EVENT_NOT_FOUND", message = "Event not found" });
        return Ok(MapDetail(ev, null));
    }

    [HttpPost]
    [Authorize(Roles = "organiser")]
    public async Task<IActionResult> Create([FromBody] CreateEventDto dto, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        var req = new CreateEventRequest(
            dto.Name, dto.EventType, dto.Description, dto.VenueName, dto.VenueAddress, dto.Timezone,
            dto.StartsAt, dto.EndsAt, dto.MaxCapacity, dto.WaitlistEnabled ?? false,
            dto.RegistrationOpensAt, dto.RegistrationClosesAt,
            dto.Classes?.Select(c => new ClassDto(c.Name, c.Description, c.SortOrder ?? 0)).ToList(),
            dto.CustomFields?.Select(f => new CustomFieldDto(f.FieldKey, f.Label, f.FieldType, f.IsRequired ?? true, f.SortOrder ?? 0)).ToList()
        );
        var ev = await _events.CreateAsync(userId, req, ct);
        return StatusCode(201, MapDetail(ev, null));
    }

    [HttpPatch("{id:guid}")]
    [Authorize(Roles = "organiser")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateEventDto dto, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        EventStatus? status = dto.Status != null && Enum.TryParse<EventStatus>(dto.Status, true, out var st) ? st : null;
        var req = new UpdateEventRequest(dto.Name, dto.Description, dto.VenueName, dto.VenueAddress,
            dto.Timezone, dto.StartsAt, dto.EndsAt, dto.MaxCapacity, dto.WaitlistEnabled,
            dto.EntryListVisible, dto.RegistrationOpensAt, dto.RegistrationClosesAt, status);
        var ev = await _events.UpdateAsync(id, userId, req, ct);
        return Ok(MapDetail(ev, null));
    }

    [HttpDelete("{id:guid}/cancel")]
    [Authorize(Roles = "organiser")]
    public async Task<IActionResult> Cancel(Guid id, [FromBody] CancelEventDto? dto, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        await _events.CancelAsync(id, userId, dto?.Reason, ct);
        return Ok(new { status = "cancelled" });
    }

    private Guid GetCurrentUserId()
    {
        var sub = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst("sub")?.Value
            ?? throw new UnauthorizedAccessException();
        return Guid.Parse(sub);
    }

    private static object MapSummary(Event e) => new
    {
        id = e.PublicId,
        name = e.Name,
        eventType = e.EventType.ToString().ToLower(),
        status = e.Status.ToString().ToLower(),
        startsAt = e.StartsAt,
        endsAt = e.EndsAt,
        venueName = e.VenueName,
        venueAddress = e.VenueAddress,
        confirmedCount = e.ConfirmedCount,
        maxCapacity = e.MaxCapacity
    };

    private static object MapDetail(Event e, List<object>? entryList) => new
    {
        id = e.PublicId,
        name = e.Name,
        eventType = e.EventType.ToString().ToLower(),
        status = e.Status.ToString().ToLower(),
        description = e.Description,
        venueName = e.VenueName,
        venueAddress = e.VenueAddress,
        startsAt = e.StartsAt,
        endsAt = e.EndsAt,
        timezone = e.Timezone,
        maxCapacity = e.MaxCapacity,
        confirmedCount = e.ConfirmedCount,
        waitlistEnabled = e.WaitlistEnabled,
        entryListVisible = e.EntryListVisible,
        registrationOpensAt = e.RegistrationOpensAt,
        registrationClosesAt = e.RegistrationClosesAt,
        cancelledReason = e.CancelledReason,
        createdAt = e.CreatedAt,
        classes = e.Classes.Select(c => new
        {
            id = c.Id,
            name = c.Name,
            description = c.Description,
            sortOrder = c.SortOrder
        }),
        customFields = e.CustomFields.Select(f => new
        {
            id = f.Id,
            fieldKey = f.FieldKey,
            label = f.Label,
            fieldType = f.FieldType.ToString().ToLower(),
            isRequired = f.IsRequired,
            sortOrder = f.SortOrder
        }),
        entryList
    };
}

// DTOs
public record ClassInputDto(string Name, string? Description, int? SortOrder);
public record CustomFieldInputDto(string FieldKey, string Label, string FieldType, bool? IsRequired, int? SortOrder);

public record CreateEventDto(
    string Name,
    string EventType,
    string? Description,
    string VenueName,
    string VenueAddress,
    string Timezone,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt,
    int MaxCapacity,
    bool? WaitlistEnabled,
    DateTimeOffset? RegistrationOpensAt,
    DateTimeOffset? RegistrationClosesAt,
    List<ClassInputDto>? Classes,
    List<CustomFieldInputDto>? CustomFields
);

public record UpdateEventDto(
    string? Name = null,
    string? Description = null,
    string? VenueName = null,
    string? VenueAddress = null,
    string? Timezone = null,
    DateTimeOffset? StartsAt = null,
    DateTimeOffset? EndsAt = null,
    int? MaxCapacity = null,
    bool? WaitlistEnabled = null,
    bool? EntryListVisible = null,
    DateTimeOffset? RegistrationOpensAt = null,
    DateTimeOffset? RegistrationClosesAt = null,
    string? Status = null
);

public record CancelEventDto(string? Reason);
