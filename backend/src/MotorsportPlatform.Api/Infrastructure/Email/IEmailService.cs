namespace MotorsportPlatform.Api.Infrastructure.Email;

public interface IEmailService
{
    Task SendEmailVerificationAsync(string toEmail, string displayName, string verificationUrl, CancellationToken ct = default);
    Task SendPasswordResetAsync(string toEmail, string displayName, string resetUrl, CancellationToken ct = default);
    Task SendRegistrationStatusChangedAsync(string toEmail, string displayName, string eventName, string newStatus, string? startNumber, CancellationToken ct = default);
    Task SendResultsPublishedAsync(string toEmail, string displayName, string eventName, string resultsUrl, CancellationToken ct = default);
    Task SendEventCancelledAsync(string toEmail, string displayName, string eventName, string eventDate, string? reason, CancellationToken ct = default);
}
