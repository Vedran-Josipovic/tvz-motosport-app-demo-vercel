namespace MotorsportPlatform.Api.Infrastructure.Email;

/// <summary>
/// Development email service that logs emails instead of sending them.
/// Replace with PostmarkEmailService in production.
/// </summary>
public class LoggingEmailService : IEmailService
{
    private readonly ILogger<LoggingEmailService> _logger;

    public LoggingEmailService(ILogger<LoggingEmailService> logger)
    {
        _logger = logger;
    }

    public Task SendEmailVerificationAsync(string toEmail, string displayName, string verificationUrl, CancellationToken ct = default)
    {
        _logger.LogInformation("[EMAIL] Verification to {Email}: {Url}", toEmail, verificationUrl);
        return Task.CompletedTask;
    }

    public Task SendPasswordResetAsync(string toEmail, string displayName, string resetUrl, CancellationToken ct = default)
    {
        _logger.LogInformation("[EMAIL] Password reset to {Email}: {Url}", toEmail, resetUrl);
        return Task.CompletedTask;
    }

    public Task SendRegistrationStatusChangedAsync(string toEmail, string displayName, string eventName, string newStatus, string? startNumber, CancellationToken ct = default)
    {
        _logger.LogInformation("[EMAIL] Registration status {Status} for {Email}, event {Event}, start# {StartNumber}", newStatus, toEmail, eventName, startNumber);
        return Task.CompletedTask;
    }

    public Task SendResultsPublishedAsync(string toEmail, string displayName, string eventName, string resultsUrl, CancellationToken ct = default)
    {
        _logger.LogInformation("[EMAIL] Results published for {Email}, event {Event}: {Url}", toEmail, eventName, resultsUrl);
        return Task.CompletedTask;
    }

    public Task SendEventCancelledAsync(string toEmail, string displayName, string eventName, string eventDate, string? reason, CancellationToken ct = default)
    {
        _logger.LogInformation("[EMAIL] Event cancelled for {Email}, event {Event} on {Date}", toEmail, eventName, eventDate);
        return Task.CompletedTask;
    }
}
