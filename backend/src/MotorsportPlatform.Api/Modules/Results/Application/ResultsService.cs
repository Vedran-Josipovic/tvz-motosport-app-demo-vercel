using Microsoft.EntityFrameworkCore;
using MotorsportPlatform.Api.Infrastructure.Data;
using MotorsportPlatform.Api.Infrastructure.Email;
using MotorsportPlatform.Api.Modules.Auth.Application;
using MotorsportPlatform.Api.Modules.Entries.Domain;
using MotorsportPlatform.Api.Modules.Events.Domain;
using MotorsportPlatform.Api.Modules.Results.Domain;
using MotorsportPlatform.Api.Shared.Domain;

namespace MotorsportPlatform.Api.Modules.Results.Application;

public record ResultRowRequest(
    Guid RegistrationPublicId,
    string Flag,
    int? TimeMs = null,
    decimal? Score = null
);

public record SaveResultsRequest(
    string ResultType,
    List<ResultRowRequest> Rows
);

public class ResultsService
{
    private readonly AppDbContext _db;
    private readonly IClock _clock;
    private readonly IEmailService _email;
    private readonly IConfiguration _config;

    public ResultsService(AppDbContext db, IClock clock, IEmailService email, IConfiguration config)
    {
        _db = db;
        _clock = clock;
        _email = email;
        _config = config;
    }

    public async Task<object> GetResultsAsync(Guid eventPublicId, CancellationToken ct)
    {
        var ev = await _db.Events
            .Include(e => e.Classes)
            .FirstOrDefaultAsync(e => e.PublicId == eventPublicId, ct)
            ?? throw new AppException("EVENT_NOT_FOUND", "Event not found", 404);

        if (ev.Status != EventStatus.ResultsPublished)
            throw new AppException("RESULTS_NOT_PUBLISHED", "Results have not been published", 404);

        var results = await _db.Results
            .Include(r => r.Registration).ThenInclude(r => r.User)
            .Include(r => r.Registration).ThenInclude(r => r.EventClass)
            .Where(r => r.EventId == ev.Id)
            .OrderBy(r => r.ClassRank)
            .ThenBy(r => r.OverallRank)
            .ToListAsync(ct);

        return BuildResultsResponse(ev, results);
    }

    public async Task<object> GetDraftResultsAsync(Guid eventPublicId, Guid organizerPublicId, CancellationToken ct)
    {
        var ev = await GetOrganizerEventAsync(eventPublicId, organizerPublicId, ct);

        var results = await _db.Results
            .Include(r => r.Registration).ThenInclude(r => r.User)
            .Include(r => r.Registration).ThenInclude(r => r.EventClass)
            .Where(r => r.EventId == ev.Id)
            .OrderBy(r => r.ClassRank)
            .ThenBy(r => r.OverallRank)
            .ToListAsync(ct);

        return BuildResultsResponse(ev, results);
    }

    public async Task<object> SaveResultsAsync(Guid eventPublicId, Guid organizerPublicId, SaveResultsRequest req, CancellationToken ct)
    {
        var ev = await GetOrganizerEventAsync(eventPublicId, organizerPublicId, ct);

        if (ev.Status != EventStatus.RegistrationClosed && ev.Status != EventStatus.ResultsPublished)
            throw new AppException("EVENT_NOT_IN_VALID_STATE", "Event must be in Registration Closed state to enter results", 400);

        var organizer = await _db.Users.FirstOrDefaultAsync(u => u.PublicId == organizerPublicId, ct)!;

        // Validate all rows first (all-or-nothing)
        var errors = new List<object>();
        var registrationIds = new List<long>();

        for (int i = 0; i < req.Rows.Count; i++)
        {
            var row = req.Rows[i];
            if (!Enum.TryParse<ResultFlag>(row.Flag, true, out var flag))
            {
                errors.Add(new { rowIndex = i, message = $"Invalid flag: {row.Flag}" });
                continue;
            }

            var reg = await _db.Registrations
                .FirstOrDefaultAsync(r => r.PublicId == row.RegistrationPublicId && r.EventId == ev.Id, ct);

            if (reg == null)
            {
                errors.Add(new { rowIndex = i, message = $"Registration not found: {row.RegistrationPublicId}" });
                continue;
            }

            if (flag == ResultFlag.Finisher)
            {
                if (req.ResultType == "time" && !row.TimeMs.HasValue)
                    errors.Add(new { rowIndex = i, message = "timeMs required for time result type" });
                else if (req.ResultType == "score" && !row.Score.HasValue)
                    errors.Add(new { rowIndex = i, message = "score required for score result type" });
            }

            registrationIds.Add(reg.Id);
        }

        if (errors.Count > 0)
            throw new AppException("VALIDATION_ERROR", "Some rows failed validation", 422);

        // Delete existing results for this event
        var existing = await _db.Results.Where(r => r.EventId == ev.Id).ToListAsync(ct);
        _db.Results.RemoveRange(existing);

        // Insert new results
        var newResults = new List<Result>();
        for (int i = 0; i < req.Rows.Count; i++)
        {
            var row = req.Rows[i];
            Enum.TryParse<ResultFlag>(row.Flag, true, out var flag);
            var reg = await _db.Registrations.FirstAsync(r => r.PublicId == row.RegistrationPublicId, ct);

            var result = new Result
            {
                EventId = ev.Id,
                RegistrationId = reg.Id,
                Flag = flag,
                TimeMs = row.TimeMs,
                Score = row.Score,
                CreatedAt = _clock.UtcNow,
                UpdatedAt = _clock.UtcNow
            };
            _db.Results.Add(result);
            newResults.Add(result);
        }

        await _db.SaveChangesAsync(ct);

        // Compute rankings
        await ComputeRankingsAsync(ev.Id, req.ResultType, ct);

        // Add audit entries for organizer
        await AddAuditEntriesAsync(ev.Id, organizer!.Id, ct);

        return await GetDraftResultsAsync(eventPublicId, organizerPublicId, ct);
    }

    public async Task<object> PublishResultsAsync(Guid eventPublicId, Guid organizerPublicId, CancellationToken ct)
    {
        var ev = await GetOrganizerEventAsync(eventPublicId, organizerPublicId, ct);

        var hasResults = await _db.Results.AnyAsync(r => r.EventId == ev.Id, ct);
        if (!hasResults)
            throw new AppException("NO_RESULTS_TO_PUBLISH", "No results to publish", 400);

        ev.Status = EventStatus.ResultsPublished;
        ev.UpdatedAt = _clock.UtcNow;

        var publishedAt = _clock.UtcNow;
        await _db.Results
            .Where(r => r.EventId == ev.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.PublishedAt, publishedAt), ct);

        await _db.SaveChangesAsync(ct);

        // Notify confirmed participants
        var confirmedRegs = await _db.Registrations
            .Include(r => r.User)
            .Where(r => r.EventId == ev.Id && r.Status == RegistrationStatus.Confirmed)
            .ToListAsync(ct);

        var baseUrl = _config["App:BaseUrl"] ?? "http://localhost:3000";
        var resultsUrl = $"{baseUrl}/events/{eventPublicId}#results";

        foreach (var reg in confirmedRegs)
        {
            _ = _email.SendResultsPublishedAsync(reg.User.Email, reg.User.DisplayName, ev.Name, resultsUrl);
        }

        return new { publishedAt };
    }

    private async Task ComputeRankingsAsync(long eventId, string resultType, CancellationToken ct)
    {
        var results = await _db.Results
            .Include(r => r.Registration)
            .Where(r => r.EventId == eventId)
            .ToListAsync(ct);

        // Rank finishers by class
        var finishers = results.Where(r => r.Flag == ResultFlag.Finisher).ToList();
        var byClass = finishers.GroupBy(r => r.Registration.EventClassId);

        foreach (var classGroup in byClass)
        {
            var ranked = resultType == "time"
                ? classGroup.OrderBy(r => r.TimeMs).ToList()
                : classGroup.OrderByDescending(r => r.Score).ToList();

            for (int i = 0; i < ranked.Count; i++)
                ranked[i].ClassRank = i + 1;
        }

        // Overall rank
        var overallRanked = resultType == "time"
            ? finishers.OrderBy(r => r.TimeMs).ToList()
            : finishers.OrderByDescending(r => r.Score).ToList();

        for (int i = 0; i < overallRanked.Count; i++)
            overallRanked[i].OverallRank = i + 1;

        // Non-finishers get null ranks
        foreach (var r in results.Where(r => r.Flag != ResultFlag.Finisher))
        {
            r.ClassRank = null;
            r.OverallRank = null;
        }

        await _db.SaveChangesAsync(ct);
    }

    private async Task AddAuditEntriesAsync(long eventId, long actorId, CancellationToken ct)
    {
        var results = await _db.Results.Where(r => r.EventId == eventId).ToListAsync(ct);
        foreach (var result in results)
        {
            _db.ResultAudits.Add(new ResultAudit
            {
                ResultId = result.Id,
                ChangedBy = actorId,
                ChangedAt = _clock.UtcNow,
                FieldName = "result_saved",
                OldValue = null,
                NewValue = $"time_ms={result.TimeMs},score={result.Score},flag={result.Flag}"
            });
        }
        await _db.SaveChangesAsync(ct);
    }

    private async Task<Event> GetOrganizerEventAsync(Guid eventPublicId, Guid organizerPublicId, CancellationToken ct)
    {
        var organizer = await _db.Users.FirstOrDefaultAsync(u => u.PublicId == organizerPublicId, ct)
            ?? throw new AppException("USER_NOT_FOUND", "User not found", 404);

        var ev = await _db.Events
            .Include(e => e.Classes)
            .Include(e => e.CoOrganisers)
            .FirstOrDefaultAsync(e => e.PublicId == eventPublicId, ct)
            ?? throw new AppException("EVENT_NOT_FOUND", "Event not found", 404);

        if (ev.OwnerUserId != organizer.Id && !ev.CoOrganisers.Any(co => co.UserId == organizer.Id))
            throw new AppException("ACCESS_DENIED", "Access denied", 403);

        return ev;
    }

    private static object BuildResultsResponse(Event ev, List<Result> results)
    {
        var byClass = ev.Classes
            .OrderBy(c => c.SortOrder)
            .Select(cls =>
            {
                var classResults = results
                    .Where(r => r.Registration.EventClassId == cls.Id)
                    .Select(MapResultRow)
                    .ToList();
                return new { className = cls.Name, results = classResults };
            }).ToList();

        var overall = results
            .Where(r => r.Flag == ResultFlag.Finisher)
            .OrderBy(r => r.OverallRank)
            .Select(MapResultRow)
            .ToList();

        return new
        {
            eventId = ev.PublicId,
            publishedAt = results.FirstOrDefault()?.PublishedAt,
            classes = byClass,
            overall
        };
    }

    private static object MapResultRow(Result r) => new
    {
        rank = r.Flag == ResultFlag.Finisher ? r.ClassRank : (int?)null,
        overallRank = r.Flag == ResultFlag.Finisher ? r.OverallRank : (int?)null,
        startNumber = r.Registration.StartNumber,
        displayName = r.Registration.User.DisplayName,
        vehicleSummary = $"{r.Registration.VehicleYear} {r.Registration.VehicleMake} {r.Registration.VehicleModel}",
        flag = r.Flag.ToString().ToLower(),
        timeMs = r.TimeMs,
        score = r.Score
    };
}
