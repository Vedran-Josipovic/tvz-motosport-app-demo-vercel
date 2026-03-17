using MotorsportPlatform.Api.Modules.Auth.Domain;

namespace MotorsportPlatform.Api.Modules.Events.Domain;

public enum EventStatus
{
    Draft,
    Published,
    RegistrationOpen,
    RegistrationClosed,
    ResultsPublished,
    Cancelled
}

public enum EventType
{
    Rally,
    Autocross,
    Hillclimb,
    TrackDay,
    Other
}

public class Event
{
    public long Id { get; set; }
    public Guid PublicId { get; set; } = Guid.NewGuid();
    public long OwnerUserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public EventType EventType { get; set; }
    public string? Description { get; set; }
    public string VenueName { get; set; } = string.Empty;
    public string VenueAddress { get; set; } = string.Empty;
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset? EndsAt { get; set; }
    public string Timezone { get; set; } = "UTC";
    public int MaxCapacity { get; set; }
    public int ConfirmedCount { get; set; }
    public bool WaitlistEnabled { get; set; }
    public bool EntryListVisible { get; set; }
    public EventStatus Status { get; set; } = EventStatus.Draft;
    public DateTimeOffset? RegistrationOpensAt { get; set; }
    public DateTimeOffset? RegistrationClosesAt { get; set; }
    public string? CancelledReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public User Owner { get; set; } = null!;
    public ICollection<EventClass> Classes { get; set; } = new List<EventClass>();
    public ICollection<EventCustomField> CustomFields { get; set; } = new List<EventCustomField>();
    public ICollection<EventCoOrganiser> CoOrganisers { get; set; } = new List<EventCoOrganiser>();
}
