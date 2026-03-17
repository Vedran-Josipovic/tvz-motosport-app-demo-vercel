namespace MotorsportPlatform.Api.Modules.Events.Domain;

public enum CustomFieldType
{
    Text,
    Number,
    Boolean
}

public class EventCustomField
{
    public long Id { get; set; }
    public long EventId { get; set; }
    public string FieldKey { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public CustomFieldType FieldType { get; set; }
    public bool IsRequired { get; set; } = true;
    public int SortOrder { get; set; }

    public Event Event { get; set; } = null!;
}
