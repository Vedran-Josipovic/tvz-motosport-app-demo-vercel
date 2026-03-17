using Microsoft.EntityFrameworkCore;
using MotorsportPlatform.Api.Infrastructure.Data;
using MotorsportPlatform.Api.Modules.Auth.Application;
using MotorsportPlatform.Api.Modules.Events.Domain;
using MotorsportPlatform.Api.Shared.Domain;

namespace MotorsportPlatform.Api.Modules.Events.Application;

public record ClassDto(string Name, string? Description, int SortOrder = 0);
public record CustomFieldDto(string FieldKey, string Label, string FieldType, bool IsRequired = true, int SortOrder = 0);

public record CreateEventRequest(
    string Name,
    string EventType,
    string? Description,
    string VenueName,
    string VenueAddress,
    string Timezone,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt,
    int MaxCapacity,
    bool WaitlistEnabled = false,
    DateTimeOffset? RegistrationOpensAt = null,
    DateTimeOffset? RegistrationClosesAt = null,
    List<ClassDto>? Classes = null,
    List<CustomFieldDto>? CustomFields = null
);

public record EventListQuery(
    string? Status = null,
    string? EventType = null,
    DateTimeOffset? DateFrom = null,
    DateTimeOffset? DateTo = null,
    string? Location = null,
    int Page = 1,
    int Limit = 20
);

public class EventService
{
    private readonly AppDbContext _db;
    private readonly IClock _clock;

    public EventService(AppDbContext db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<Event> CreateAsync(Guid ownerPublicId, CreateEventRequest req, CancellationToken ct)
    {
        var owner = await _db.Users.FirstOrDefaultAsync(u => u.PublicId == ownerPublicId, ct)
            ?? throw new AppException("USER_NOT_FOUND", "User not found", 404);

        if (!Enum.TryParse<EventType>(req.EventType, true, out var eventType))
            throw new AppException("VALIDATION_ERROR", $"Invalid event type: {req.EventType}", 422);

        var ev = new Event
        {
            OwnerUserId = owner.Id,
            Name = req.Name,
            EventType = eventType,
            Description = req.Description,
            VenueName = req.VenueName,
            VenueAddress = req.VenueAddress,
            Timezone = req.Timezone,
            StartsAt = req.StartsAt,
            EndsAt = req.EndsAt,
            MaxCapacity = req.MaxCapacity,
            WaitlistEnabled = req.WaitlistEnabled,
            RegistrationOpensAt = req.RegistrationOpensAt,
            RegistrationClosesAt = req.RegistrationClosesAt,
            Status = EventStatus.Draft,
            CreatedAt = _clock.UtcNow,
            UpdatedAt = _clock.UtcNow
        };

        _db.Events.Add(ev);
        await _db.SaveChangesAsync(ct);

        // Add classes
        if (req.Classes != null)
        {
            foreach (var cls in req.Classes)
            {
                _db.EventClasses.Add(new EventClass
                {
                    EventId = ev.Id,
                    Name = cls.Name,
                    Description = cls.Description,
                    SortOrder = cls.SortOrder
                });
            }
        }

        // Add custom fields
        if (req.CustomFields != null)
        {
            foreach (var field in req.CustomFields)
            {
                if (!Enum.TryParse<CustomFieldType>(field.FieldType, true, out var fieldType))
                    throw new AppException("VALIDATION_ERROR", $"Invalid field type: {field.FieldType}", 422);

                _db.EventCustomFields.Add(new EventCustomField
                {
                    EventId = ev.Id,
                    FieldKey = field.FieldKey,
                    Label = field.Label,
                    FieldType = fieldType,
                    IsRequired = field.IsRequired,
                    SortOrder = field.SortOrder
                });
            }
        }

        await _db.SaveChangesAsync(ct);
        return await GetByIdInternalAsync(ev.Id, ct) ?? throw new InvalidOperationException();
    }

    public async Task<(List<Event> Items, int Total)> ListPublicAsync(EventListQuery query, CancellationToken ct)
    {
        var defaultStatuses = new[] { EventStatus.Published, EventStatus.RegistrationOpen, EventStatus.RegistrationClosed, EventStatus.ResultsPublished };

        var q = _db.Events
            .Include(e => e.Classes)
            .AsQueryable();

        if (!string.IsNullOrEmpty(query.Status))
        {
            var statuses = query.Status.Split(',')
                .Select(s => Enum.TryParse<EventStatus>(s, true, out var st) ? st : (EventStatus?)null)
                .Where(s => s != null)
                .Select(s => s!.Value)
                .ToArray();
            q = q.Where(e => statuses.Contains(e.Status));
        }
        else
        {
            q = q.Where(e => defaultStatuses.Contains(e.Status));
        }

        if (!string.IsNullOrEmpty(query.EventType) && Enum.TryParse<EventType>(query.EventType, true, out var et))
            q = q.Where(e => e.EventType == et);

        if (query.DateFrom.HasValue)
            q = q.Where(e => e.StartsAt >= query.DateFrom.Value);

        if (query.DateTo.HasValue)
            q = q.Where(e => e.StartsAt <= query.DateTo.Value);

        if (!string.IsNullOrEmpty(query.Location))
        {
            var loc = query.Location.ToLower();
            q = q.Where(e => e.VenueName.ToLower().Contains(loc) || e.VenueAddress.ToLower().Contains(loc));
        }

        var total = await q.CountAsync(ct);
        var limit = Math.Min(query.Limit, 100);
        var items = await q
            .OrderBy(e => e.StartsAt)
            .Skip((query.Page - 1) * limit)
            .Take(limit)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<(List<Event> Items, int Total)> ListOrganizerAsync(Guid ownerPublicId, int page, int limit, CancellationToken ct)
    {
        var owner = await _db.Users.FirstOrDefaultAsync(u => u.PublicId == ownerPublicId, ct);
        if (owner == null) return (new List<Event>(), 0);

        var q = _db.Events
            .Include(e => e.Classes)
            .Where(e => e.OwnerUserId == owner.Id);

        var total = await q.CountAsync(ct);
        var items = await q
            .OrderByDescending(e => e.StartsAt)
            .Skip((page - 1) * Math.Min(limit, 100))
            .Take(Math.Min(limit, 100))
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<Event?> GetPublicByPublicIdAsync(Guid publicId, CancellationToken ct)
    {
        var ev = await _db.Events
            .Include(e => e.Classes.OrderBy(c => c.SortOrder))
            .Include(e => e.CustomFields.OrderBy(f => f.SortOrder))
            .Include(e => e.Owner)
            .FirstOrDefaultAsync(e => e.PublicId == publicId, ct);

        if (ev == null || ev.Status == EventStatus.Draft) return null;
        return ev;
    }

    public async Task<Event?> GetOrganizerEventAsync(Guid publicId, Guid ownerPublicId, CancellationToken ct)
    {
        var owner = await _db.Users.FirstOrDefaultAsync(u => u.PublicId == ownerPublicId, ct);
        if (owner == null) return null;

        return await _db.Events
            .Include(e => e.Classes.OrderBy(c => c.SortOrder))
            .Include(e => e.CustomFields.OrderBy(f => f.SortOrder))
            .Include(e => e.CoOrganisers)
            .FirstOrDefaultAsync(e => e.PublicId == publicId &&
                (e.OwnerUserId == owner.Id || e.CoOrganisers.Any(co => co.UserId == owner.Id)), ct);
    }

    public async Task<Event> UpdateAsync(Guid publicId, Guid ownerPublicId, UpdateEventRequest req, CancellationToken ct)
    {
        var ev = await GetOrganizerEventAsync(publicId, ownerPublicId, ct)
            ?? throw new AppException("NOT_EVENT_OWNER", "Event not found or access denied", 403);

        if (req.Name != null) ev.Name = req.Name;
        if (req.Description != null) ev.Description = req.Description;
        if (req.VenueName != null) ev.VenueName = req.VenueName;
        if (req.VenueAddress != null) ev.VenueAddress = req.VenueAddress;
        if (req.Timezone != null) ev.Timezone = req.Timezone;
        if (req.StartsAt.HasValue) ev.StartsAt = req.StartsAt.Value;
        if (req.EndsAt.HasValue) ev.EndsAt = req.EndsAt.Value;
        if (req.MaxCapacity.HasValue) ev.MaxCapacity = req.MaxCapacity.Value;
        if (req.WaitlistEnabled.HasValue) ev.WaitlistEnabled = req.WaitlistEnabled.Value;
        if (req.EntryListVisible.HasValue) ev.EntryListVisible = req.EntryListVisible.Value;
        if (req.RegistrationOpensAt.HasValue) ev.RegistrationOpensAt = req.RegistrationOpensAt.Value;
        if (req.RegistrationClosesAt.HasValue) ev.RegistrationClosesAt = req.RegistrationClosesAt.Value;

        if (req.Status.HasValue)
        {
            ValidateStatusTransition(ev.Status, req.Status.Value);
            ev.Status = req.Status.Value;
        }

        ev.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(ct);
        return await GetByIdInternalAsync(ev.Id, ct) ?? throw new InvalidOperationException();
    }

    public async Task CancelAsync(Guid publicId, Guid ownerPublicId, string? reason, CancellationToken ct)
    {
        var ev = await GetOrganizerEventAsync(publicId, ownerPublicId, ct)
            ?? throw new AppException("NOT_EVENT_OWNER", "Event not found or access denied", 403);

        if (ev.Status == EventStatus.Cancelled)
            throw new AppException("ALREADY_CANCELLED", "Event is already cancelled", 409);

        ev.Status = EventStatus.Cancelled;
        ev.CancelledReason = reason;
        ev.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(ct);
    }

    private static void ValidateStatusTransition(EventStatus from, EventStatus to)
    {
        var valid = (from, to) switch
        {
            (EventStatus.Draft, EventStatus.Published) => true,
            (EventStatus.Published, EventStatus.RegistrationOpen) => true,
            (EventStatus.RegistrationOpen, EventStatus.RegistrationClosed) => true,
            (EventStatus.RegistrationClosed, EventStatus.ResultsPublished) => true,
            (_, EventStatus.Cancelled) => true,
            _ => false
        };

        if (!valid)
            throw new AppException("INVALID_STATUS_TRANSITION", $"Cannot transition from {from} to {to}", 409);
    }

    private async Task<Event?> GetByIdInternalAsync(long id, CancellationToken ct)
    {
        return await _db.Events
            .Include(e => e.Classes.OrderBy(c => c.SortOrder))
            .Include(e => e.CustomFields.OrderBy(f => f.SortOrder))
            .Include(e => e.Owner)
            .FirstOrDefaultAsync(e => e.Id == id, ct);
    }
}

public record UpdateEventRequest(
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
    EventStatus? Status = null
);
