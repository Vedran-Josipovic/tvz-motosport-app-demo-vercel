namespace MotorsportPlatform.Api.Modules.Events.Domain;

public class EventClass
{
    public long Id { get; set; }
    public long EventId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SortOrder { get; set; }

    public Event Event { get; set; } = null!;
}
