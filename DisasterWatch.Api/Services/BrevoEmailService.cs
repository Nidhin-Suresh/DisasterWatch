using System.Net.Http.Json;
using DisasterWatch.Api.Services.Interfaces;

namespace DisasterWatch.Api.Services;

public class BrevoEmailService : IEmailService
{
    private const string BrevoEmailEndpoint =
        "https://api.brevo.com/v3/smtp/email";

    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<BrevoEmailService> _logger;

    public BrevoEmailService(
        HttpClient httpClient,
        IConfiguration configuration,
        ILogger<BrevoEmailService> logger)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SendEmailAsync(
        string recipientEmail,
        string recipientName,
        string subject,
        string htmlContent,
        string? textContent = null,
        CancellationToken cancellationToken = default)
    {
        var apiKey = _configuration["Brevo:ApiKey"]?.Trim();        var senderEmail = _configuration["Brevo:SenderEmail"];
        var senderName = _configuration["Brevo:SenderName"];

        if (string.IsNullOrWhiteSpace(apiKey) ||
            string.IsNullOrWhiteSpace(senderEmail) ||
            string.IsNullOrWhiteSpace(senderName))
        {
            throw new InvalidOperationException(
                "Brevo email configuration is incomplete.");
        }

        var payload = new Dictionary<string, object>
        {
            ["sender"] = new
            {
                name = senderName,
                email = senderEmail
            },
            ["to"] = new[]
            {
                new
                {
                    email = recipientEmail,
                    name = recipientName
                }
            },
            ["subject"] = subject,
            ["htmlContent"] = htmlContent
        };

        if (!string.IsNullOrWhiteSpace(textContent))
        {
            payload["textContent"] = textContent;
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            BrevoEmailEndpoint);

        request.Headers.Add("api-key", apiKey);
        request.Content = JsonContent.Create(payload);

        using var response = await _httpClient.SendAsync(
            request,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError(
                "Brevo email request failed with status code {StatusCode}.",
                (int)response.StatusCode);

            throw new HttpRequestException(
                $"Brevo email request failed with status code {(int)response.StatusCode}.",
                null,
                response.StatusCode);
        }

        _logger.LogInformation(
            "Email successfully accepted by Brevo for {RecipientEmail}.",
            recipientEmail);
    }
}