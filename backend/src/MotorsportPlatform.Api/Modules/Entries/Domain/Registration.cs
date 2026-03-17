using MotorsportPlatform.Api.Modules.Auth.Domain;
using MotorsportPlatform.Api.Modules.Events.Domain;

namespace MotorsportPlatform.Api.Modules.Entries.Domain;

public enum RegistrationStatus
{
    Pending,
    Confirmed,
    Waitlisted,
    Rejected,
    Withdrawn
}

public enum DriveConfig
{
    FWD,
    RWD,
    AWD,
    FourWD
}

public class Registration
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.NewGuid();
    public long EventId { get; set; }
    public long UserId { get; set; }
    public long EventClassId { get; set; }
    public RegistrationStatus Status { get; set; } = RegistrationStatus.Pending;
    public int? StartNumber { get; set; }
    public string VehicleMake { get; set; } = string.Empty;
    public string VehicleModel { get; set; } = string.Empty;
    public short VehicleYear { get; set; }
    public int EngineCc { get; set; }
    public string DriveConfig { get; set; } = string.Empty;
    public Dictionary<string, object>? CustomFieldValues { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
    public DateTimeOffset StatusChangedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Event Event { get; set; } = null!;
    public User User { get; set; } = null!;
    public EventClass EventClass { get; set; } = null!;
}
