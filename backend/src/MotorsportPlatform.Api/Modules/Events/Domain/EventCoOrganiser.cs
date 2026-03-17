using MotorsportPlatform.Api.Modules.Auth.Domain;

namespace MotorsportPlatform.Api.Modules.Events.Domain;

public class EventCoOrganiser
{
    public long EventId { get; set; }
    public long UserId { get; set; }
    public DateTimeOffset AddedAt { get; set; }

    public Event Event { get; set; } = null!;
    public User User { get; set; } = null!;
}
