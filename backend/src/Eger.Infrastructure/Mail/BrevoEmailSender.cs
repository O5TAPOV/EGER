using System.Net.Http.Json;
using Eger.Application.Abstractions;
using Eger.Application.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Eger.Infrastructure.Mail;

// Надсилання через HTTPS API Brevo (порт 443). Потрібне там, де SMTP-порти 587/465
// заблоковані провайдером або VPN, а звичайний HTTPS проходить.
public class BrevoEmailSender : IEmailSender
{
    private static readonly HttpClient Http = new()
    {
        BaseAddress = new Uri("https://api.brevo.com/"),
        Timeout = TimeSpan.FromSeconds(15)
    };

    private readonly IConfiguration _configuration;
    private readonly ILogger<BrevoEmailSender> _logger;

    public BrevoEmailSender(IConfiguration configuration, ILogger<BrevoEmailSender> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_configuration["Brevo:ApiKey"]);

    public async Task SendAuthCodeAsync(string email, string code, CancellationToken ct = default)
    {
        var apiKey = _configuration["Brevo:ApiKey"]?.Trim();
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new AppException(503, "Надсилання коду на пошту не налаштовано.");

        var from = _configuration["Brevo:From"]?.Trim();
        if (string.IsNullOrWhiteSpace(from))
            from = _configuration["Smtp:From"]?.Trim();
        if (string.IsNullOrWhiteSpace(from))
            throw new AppException(503, "Не задано адресу відправника (BREVO_FROM).");

        var payload = new
        {
            sender = new { name = "EGER", email = from },
            to = new[] { new { email } },
            subject = AuthCodeEmail.Subject(code),
            htmlContent = AuthCodeEmail.Html(code),
            textContent = AuthCodeEmail.Text(code)
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, "v3/smtp/email")
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Add("api-key", apiKey);
        request.Headers.Add("accept", "application/json");

        try
        {
            using var response = await Http.SendAsync(request, ct);
            if (response.IsSuccessStatusCode)
                return;

            var body = await response.Content.ReadAsStringAsync(ct);
            _logger.LogWarning("Brevo відхилив лист: {Status} {Body}", (int)response.StatusCode, body);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(ex, "Не вдалося звернутися до Brevo");
        }

        throw new AppException(503, "Не вдалося надіслати код на пошту. Перевірте BREVO_API_KEY і відправника.");
    }
}
