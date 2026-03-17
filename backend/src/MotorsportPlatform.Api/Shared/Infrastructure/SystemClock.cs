using MotorsportPlatform.Api.Shared.Domain;

namespace MotorsportPlatform.Api.Shared.Infrastructure;

public class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
