namespace MotorsportPlatform.Api.Shared.Domain;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
