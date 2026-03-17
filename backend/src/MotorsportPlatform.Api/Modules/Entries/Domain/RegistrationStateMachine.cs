namespace MotorsportPlatform.Api.Modules.Entries.Domain;

public static class RegistrationStateMachine
{
    private static readonly Dictionary<(RegistrationStatus From, RegistrationStatus To), bool> ValidTransitions = new()
    {
        { (RegistrationStatus.Pending, RegistrationStatus.Confirmed), true },
        { (RegistrationStatus.Pending, RegistrationStatus.Rejected), true },
        { (RegistrationStatus.Pending, RegistrationStatus.Withdrawn), true },
        { (RegistrationStatus.Waitlisted, RegistrationStatus.Withdrawn), true },
        { (RegistrationStatus.Waitlisted, RegistrationStatus.Pending), true }, // auto-promote
        { (RegistrationStatus.Confirmed, RegistrationStatus.Withdrawn), true },
    };

    public static bool CanTransition(RegistrationStatus from, RegistrationStatus to)
    {
        return ValidTransitions.ContainsKey((from, to));
    }
}
