namespace DisasterWatch.Api.Services.Interfaces;

public interface IEmailService
{
    Task SendEmailAsync(
        string recipientEmail,
        string recipientName,
        string subject,
        string htmlContent,
        string? textContent = null,
        CancellationToken cancellationToken = default);
}