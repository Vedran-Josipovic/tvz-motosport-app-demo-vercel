namespace MotorsportPlatform.Api.Modules.Auth.Domain;

public class UserRole
{
    public long UserId { get; set; }
    public string Role { get; set; } = string.Empty;
    public DateTimeOffset GrantedAt { get; set; }

    public User User { get; set; } = null!;
}

public static class Roles
{
    public const string Participant = "participant";
    public const string Organiser = "organiser";
    public const string Admin = "admin";
}
