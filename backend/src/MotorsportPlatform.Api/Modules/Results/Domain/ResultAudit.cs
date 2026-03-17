using MotorsportPlatform.Api.Modules.Auth.Domain;

namespace MotorsportPlatform.Api.Modules.Results.Domain;

public class ResultAudit
{
    public long Id { get; set; }
    public long ResultId { get; set; }
    public long ChangedBy { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
    public string FieldName { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }

    public Result Result { get; set; } = null!;
    public User ChangedByUser { get; set; } = null!;
}
