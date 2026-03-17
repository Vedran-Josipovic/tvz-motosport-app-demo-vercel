using System.Text;
using Microsoft.EntityFrameworkCore;
using MotorsportPlatform.Api.Infrastructure.Data;
using MotorsportPlatform.Api.Infrastructure.Email;
using MotorsportPlatform.Api.Modules.Auth.Application;
using MotorsportPlatform.Api.Modules.Entries.Domain;
using MotorsportPlatform.Api.Modules.Events.Domain;
using MotorsportPlatform.Api.Shared.Domain;

namespace MotorsportPlatform.Api.Modules.Entries.Application;

public record SubmitRegistrationRequest(
    long EventClassId,
    string VehicleMake,
    string VehicleModel,
    short VehicleYear,
    int EngineCc,
    string DriveConfig,
    Dictionary<string, object>? CustomFieldValues = null
);

public class RegistrationService
{
    private readonly AppDbContext _db;
    private readonly IClock _clock;
    private readonly IEmailService _email;

    public RegistrationService(AppDbContext db, IClock clock, IEmailService email)
    {
        _db = db;
        _clock = clock;
        _email = email;
    }

    public async Task<Registration> SubmitAsync(Guid eventPublicId, Guid userPublicId, SubmitRegistrationRequest req, CancellationToken ct)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.PublicId == userPublicId, ct)
            ?? throw new AppException("USER_NOT_FOUND", "User not found", 404);

        var ev = await _db.Events
            .Include(e => e.Classes)
            .Include(e => e.CustomFields)
            .FirstOrDefaultAsync(e => e.PublicId == eventPublicId, ct)
            ?? throw new AppException("EVENT_NOT_FOUND", "Event not found", 404);

        if (ev.Status != EventStatus.RegistrationOpen)
            throw new AppException("REGISTRATION_CLOSED", "Registration is not open for this event", 400);

        if (ev.RegistrationOpensAt.HasValue && _clock.UtcNow < ev.RegistrationOpensAt.Value)
            throw new AppException("REGISTRATION_CLOSED", "Registration has not opened yet", 400);

        if (ev.RegistrationClosesAt.HasValue && _clock.UtcNow > ev.RegistrationClosesAt.Value)
            throw new AppException("REGISTRATION_CLOSED", "Registration has closed", 400);

        // Check for duplicate active registration
        var existing = await _db.Registrations.FirstOrDefaultAsync(r =>
            r.EventId == ev.Id && r.UserId == user.Id &&
            (r.Status == RegistrationStatus.Pending || r.Status == RegistrationStatus.Confirmed || r.Status == RegistrationStatus.Waitlisted), ct);

        if (existing != null)
            throw new AppException("DUPLICATE_REGISTRATION", "You already have an active registration for this event", 409);

        var eventClass = ev.Classes.FirstOrDefault(c => c.Id == req.EventClassId)
            ?? throw new AppException("CLASS_NOT_FOUND", "Competition class not found for this event", 404);

        // Validate drive config
        var validDriveConfigs = new[] { "FWD", "RWD", "AWD", "4WD" };
        if (!validDriveConfigs.Contains(req.DriveConfig.ToUpper()))
            throw new AppException("VALIDATION_ERROR", "Invalid drive configuration", 422);

        // Determine status (capacity check done under lock)
        RegistrationStatus status;
        using var tx = await _db.Database.BeginTransactionAsync(ct);
        try
        {
            // Lock event row for capacity check
            var lockedEvent = await _db.Events
                .FromSqlRaw("SELECT * FROM app.events WHERE id = {0} FOR UPDATE", ev.Id)
                .FirstAsync(ct);

            if (lockedEvent.ConfirmedCount >= lockedEvent.MaxCapacity)
            {
                if (lockedEvent.WaitlistEnabled)
                    status = RegistrationStatus.Waitlisted;
                else
                    throw new AppException("EVENT_FULL", "This event has reached its maximum capacity", 409);
            }
            else
            {
                status = RegistrationStatus.Pending;
            }

            var registration = new Registration
            {
                EventId = ev.Id,
                UserId = user.Id,
                EventClassId = eventClass.Id,
                Status = status,
                VehicleMake = req.VehicleMake,
                VehicleModel = req.VehicleModel,
                VehicleYear = req.VehicleYear,
                EngineCc = req.EngineCc,
                DriveConfig = req.DriveConfig.ToUpper(),
                CustomFieldValues = req.CustomFieldValues,
                SubmittedAt = _clock.UtcNow,
                StatusChangedAt = _clock.UtcNow,
                CreatedAt = _clock.UtcNow,
                UpdatedAt = _clock.UtcNow
            };

            _db.Registrations.Add(registration);
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            // Send notification async (best effort)
            _ = _email.SendRegistrationStatusChangedAsync(
                user.Email, user.DisplayName, ev.Name, status.ToString().ToLower(), null);

            return await GetRegistrationWithDetailsAsync(registration.Id, ct) ?? registration;
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<(List<Registration> Items, StatusCounts Counts, int Total)> GetEventRegistrationsAsync(
        Guid eventPublicId, Guid organizerPublicId, string? statusFilter, int page, int limit, CancellationToken ct)
    {
        var organizer = await _db.Users.FirstOrDefaultAsync(u => u.PublicId == organizerPublicId, ct)
            ?? throw new AppException("USER_NOT_FOUND", "User not found", 404);

        var ev = await _db.Events
            .Include(e => e.CoOrganisers)
            .FirstOrDefaultAsync(e => e.PublicId == eventPublicId, ct)
            ?? throw new AppException("EVENT_NOT_FOUND", "Event not found", 404);

        if (ev.OwnerUserId != organizer.Id && !ev.CoOrganisers.Any(co => co.UserId == organizer.Id))
            throw new AppException("ACCESS_DENIED", "Access denied", 403);

        var q = _db.Registrations
            .Include(r => r.User)
            .Include(r => r.EventClass)
            .Where(r => r.EventId == ev.Id);

        if (!string.IsNullOrEmpty(statusFilter) && Enum.TryParse<RegistrationStatus>(statusFilter, true, out var sf))
            q = q.Where(r => r.Status == sf);

        var counts = await GetStatusCountsAsync(ev.Id, ct);
        var total = await q.CountAsync(ct);
        var items = await q
            .OrderBy(r => r.SubmittedAt)
            .Skip((page - 1) * limit)
            .Take(limit)
            .ToListAsync(ct);

        return (items, counts, total);
    }

    public async Task<Registration?> GetByPublicIdAsync(Guid publicId, Guid requestingUserPublicId, CancellationToken ct)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.PublicId == requestingUserPublicId, ct);
        if (user == null) return null;

        var reg = await _db.Registrations
            .Include(r => r.User)
            .Include(r => r.EventClass)
            .Include(r => r.Event)
            .FirstOrDefaultAsync(r => r.PublicId == publicId, ct);

        if (reg == null) return null;

        // Access: own registration or organiser of event
        if (reg.UserId == user.Id) return reg;

        var ev = await _db.Events
            .Include(e => e.CoOrganisers)
            .FirstOrDefaultAsync(e => e.Id == reg.EventId, ct);

        if (ev != null && (ev.OwnerUserId == user.Id || ev.CoOrganisers.Any(co => co.UserId == user.Id)))
            return reg;

        return null;
    }

    public async Task<Registration> UpdateRegistrationAsync(
        Guid registrationPublicId, Guid organizerPublicId,
        string? status, long? eventClassId, int? startNumber, CancellationToken ct)
    {
        var organizer = await _db.Users.FirstOrDefaultAsync(u => u.PublicId == organizerPublicId, ct)
            ?? throw new AppException("USER_NOT_FOUND", "User not found", 404);

        var reg = await _db.Registrations
            .Include(r => r.User)
            .Include(r => r.EventClass)
            .Include(r => r.Event).ThenInclude(e => e.CoOrganisers)
            .FirstOrDefaultAsync(r => r.PublicId == registrationPublicId, ct)
            ?? throw new AppException("NOT_FOUND", "Registration not found", 404);

        var ev = reg.Event;
        if (ev.OwnerUserId != organizer.Id && !ev.CoOrganisers.Any(co => co.UserId == organizer.Id))
            throw new AppException("ACCESS_DENIED", "Access denied", 403);

        if (status != null && Enum.TryParse<RegistrationStatus>(status, true, out var newStatus))
        {
            if (!RegistrationStateMachine.CanTransition(reg.Status, newStatus))
                throw new AppException("INVALID_STATUS_TRANSITION", $"Cannot transition from {reg.Status} to {newStatus}", 409);

            var oldStatus = reg.Status;
            reg.Status = newStatus;
            reg.StatusChangedAt = _clock.UtcNow;

            // If confirming, increment capacity counter
            if (newStatus == RegistrationStatus.Confirmed)
            {
                using var tx = await _db.Database.BeginTransactionAsync(ct);
                var lockedEvent = await _db.Events
                    .FromSqlRaw("SELECT * FROM app.events WHERE id = {0} FOR UPDATE", ev.Id)
                    .FirstAsync(ct);

                if (lockedEvent.ConfirmedCount >= lockedEvent.MaxCapacity)
                    throw new AppException("EVENT_FULL", "Event has reached maximum capacity", 409);

                lockedEvent.ConfirmedCount++;
                reg.UpdatedAt = _clock.UtcNow;
                await _db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            else if (oldStatus == RegistrationStatus.Confirmed && newStatus == RegistrationStatus.Withdrawn)
            {
                ev.ConfirmedCount = Math.Max(0, ev.ConfirmedCount - 1);
            }

            _ = _email.SendRegistrationStatusChangedAsync(
                reg.User.Email, reg.User.DisplayName, ev.Name,
                newStatus.ToString().ToLower(), reg.StartNumber?.ToString());
        }

        if (startNumber.HasValue)
        {
            var taken = await _db.Registrations.FirstOrDefaultAsync(r =>
                r.EventId == ev.Id && r.StartNumber == startNumber && r.Id != reg.Id, ct);
            if (taken != null)
                throw new AppException("START_NUMBER_TAKEN", "Start number already assigned", 409,
                    new Dictionary<string, string> { { "conflictingRegistrationId", taken.PublicId.ToString() } });
            reg.StartNumber = startNumber;
        }

        if (eventClassId.HasValue)
        {
            var cls = await _db.EventClasses.FirstOrDefaultAsync(c => c.Id == eventClassId.Value && c.EventId == ev.Id, ct);
            if (cls != null) reg.EventClassId = cls.Id;
        }

        reg.UpdatedAt = _clock.UtcNow;
        await _db.SaveChangesAsync(ct);
        return await GetRegistrationWithDetailsAsync(reg.Id, ct) ?? reg;
    }

    public async Task<Registration> WithdrawAsync(Guid registrationPublicId, Guid userPublicId, CancellationToken ct)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.PublicId == userPublicId, ct)
            ?? throw new AppException("USER_NOT_FOUND", "User not found", 404);

        var reg = await _db.Registrations
            .Include(r => r.User)
            .Include(r => r.Event)
            .FirstOrDefaultAsync(r => r.PublicId == registrationPublicId && r.UserId == user.Id, ct)
            ?? throw new AppException("NOT_FOUND", "Registration not found", 404);

        if (!RegistrationStateMachine.CanTransition(reg.Status, RegistrationStatus.Withdrawn))
            throw new AppException("CANNOT_WITHDRAW", $"Cannot withdraw a registration in {reg.Status} status", 400);

        if (reg.Event.StartsAt <= _clock.UtcNow)
            throw new AppException("CANNOT_WITHDRAW", "Cannot withdraw after event has started", 400);

        var wasConfirmed = reg.Status == RegistrationStatus.Confirmed;
        reg.Status = RegistrationStatus.Withdrawn;
        reg.StatusChangedAt = _clock.UtcNow;
        reg.UpdatedAt = _clock.UtcNow;

        if (wasConfirmed)
            reg.Event.ConfirmedCount = Math.Max(0, reg.Event.ConfirmedCount - 1);

        await _db.SaveChangesAsync(ct);

        // Auto-promote waitlisted if applicable
        if (wasConfirmed && reg.Event.WaitlistEnabled)
            _ = PromoteWaitlistedAsync(reg.EventId, ct);

        return reg;
    }

    public async Task<string> ExportCsvAsync(Guid eventPublicId, Guid organizerPublicId, CancellationToken ct)
    {
        var organizer = await _db.Users.FirstOrDefaultAsync(u => u.PublicId == organizerPublicId, ct)
            ?? throw new AppException("USER_NOT_FOUND", "User not found", 404);

        var ev = await _db.Events
            .Include(e => e.CoOrganisers)
            .FirstOrDefaultAsync(e => e.PublicId == eventPublicId, ct)
            ?? throw new AppException("EVENT_NOT_FOUND", "Event not found", 404);

        if (ev.OwnerUserId != organizer.Id && !ev.CoOrganisers.Any(co => co.UserId == organizer.Id))
            throw new AppException("ACCESS_DENIED", "Access denied", 403);

        var registrations = await _db.Registrations
            .Include(r => r.User)
            .Include(r => r.EventClass)
            .Where(r => r.EventId == ev.Id && r.Status == RegistrationStatus.Confirmed)
            .OrderBy(r => r.StartNumber)
            .ToListAsync(ct);

        var sb = new StringBuilder();
        sb.AppendLine("start_number,display_name,class_name,vehicle_make,vehicle_model,vehicle_year,engine_cc,drive_config");
        foreach (var r in registrations)
        {
            sb.AppendLine($"{r.StartNumber},{EscapeCsv(r.User.DisplayName)},{EscapeCsv(r.EventClass.Name)},{EscapeCsv(r.VehicleMake)},{EscapeCsv(r.VehicleModel)},{r.VehicleYear},{r.EngineCc},{r.DriveConfig}");
        }
        return sb.ToString();
    }

    public async Task<List<Registration>> GetConfirmedEntriesAsync(long eventId, CancellationToken ct)
    {
        return await _db.Registrations
            .Include(r => r.User)
            .Include(r => r.EventClass)
            .Where(r => r.EventId == eventId && r.Status == RegistrationStatus.Confirmed)
            .OrderBy(r => r.StartNumber)
            .ToListAsync(ct);
    }

    private async Task PromoteWaitlistedAsync(long eventId, CancellationToken ct)
    {
        try
        {
            var next = await _db.Registrations
                .Include(r => r.User)
                .Include(r => r.Event)
                .Where(r => r.EventId == eventId && r.Status == RegistrationStatus.Waitlisted)
                .OrderBy(r => r.SubmittedAt)
                .FirstOrDefaultAsync(ct);

            if (next == null) return;

            next.Status = RegistrationStatus.Pending;
            next.StatusChangedAt = _clock.UtcNow;
            next.UpdatedAt = _clock.UtcNow;
            await _db.SaveChangesAsync(ct);

            _ = _email.SendRegistrationStatusChangedAsync(
                next.User.Email, next.User.DisplayName, next.Event.Name, "pending", null);
        }
        catch { /* best effort */ }
    }

    private async Task<StatusCounts> GetStatusCountsAsync(long eventId, CancellationToken ct)
    {
        var counts = await _db.Registrations
            .Where(r => r.EventId == eventId)
            .GroupBy(r => r.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        return new StatusCounts(
            counts.FirstOrDefault(c => c.Status == RegistrationStatus.Pending)?.Count ?? 0,
            counts.FirstOrDefault(c => c.Status == RegistrationStatus.Confirmed)?.Count ?? 0,
            counts.FirstOrDefault(c => c.Status == RegistrationStatus.Waitlisted)?.Count ?? 0,
            counts.FirstOrDefault(c => c.Status == RegistrationStatus.Rejected)?.Count ?? 0,
            counts.FirstOrDefault(c => c.Status == RegistrationStatus.Withdrawn)?.Count ?? 0
        );
    }

    private async Task<long> GetClassIdByPublicIdAsync(Guid classPublicId, long eventId, CancellationToken ct)
    {
        // EventClasses don't have a public_id in spec, we use the numeric ID passed as UUID-formatted long
        // Actually the spec uses UUID for event class ID in API - let's look up by the class's numeric ID
        // We'll treat the Guid as the class public ID stored in a separate field or use the long ID
        // For simplicity, we'll store the class ID in the Guid fields
        var cls = await _db.EventClasses.FirstOrDefaultAsync(c => c.EventId == eventId && c.Id == (long)BitConverter.ToInt64(classPublicId.ToByteArray(), 0), ct);
        return cls?.Id ?? 0;
    }

    private async Task<Registration?> GetRegistrationWithDetailsAsync(long id, CancellationToken ct)
    {
        return await _db.Registrations
            .Include(r => r.User)
            .Include(r => r.EventClass)
            .Include(r => r.Event)
            .FirstOrDefaultAsync(r => r.Id == id, ct);
    }

    private static string EscapeCsv(string value) =>
        value.Contains(',') || value.Contains('"') ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
}

public record StatusCounts(int Pending, int Confirmed, int Waitlisted, int Rejected, int Withdrawn);
