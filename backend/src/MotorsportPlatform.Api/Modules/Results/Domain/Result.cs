using MotorsportPlatform.Api.Modules.Entries.Domain;
using MotorsportPlatform.Api.Modules.Events.Domain;

namespace MotorsportPlatform.Api.Modules.Results.Domain;

public enum ResultFlag
{
    Finisher,
    Dns,
    Dnf,
    Dsq
}

public class Result
{
    public long Id { get; set; }
    public long EventId { get; set; }
    public long RegistrationId { get; set; }
    public ResultFlag Flag { get; set; } = ResultFlag.Finisher;
    public int? TimeMs { get; set; }
    public decimal? Score { get; set; }
    public int? ClassRank { get; set; }
    public int? OverallRank { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Event Event { get; set; } = null!;
    public Registration Registration { get; set; } = null!;
    public ICollection<ResultAudit> AuditLog { get; set; } = new List<ResultAudit>();
}
