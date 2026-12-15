using System.Net;
using System.Net.Http.Json;
using System.Net.Mail;

// Sends e-mail either through Brevo's HTTPS API (preferred on hosts such as
// Railway that block outbound SMTP ports 465/587) or through Gmail SMTP.
//
// Configuration (environment variables use "__" instead of ":"):
//   EmailSettings:SenderEmail  - "From" address (required)
//   EmailSettings:SenderName   - display name (optional, default "SynNB")
//   EmailSettings:BrevoApiKey  - if set, mail is sent via Brevo HTTPS API
//   EmailSettings:AppPassword  - Gmail app password, used when no Brevo key is set
public class EmailService
{
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<EmailService> _logger;

    public EmailService(
        IConfiguration configuration,
        IHttpClientFactory httpClientFactory,
        ILogger<EmailService> logger)
    {
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task SendEmailAsync(
        string recipient,
        string subject,
        string body)
    {
        var senderEmail = _configuration["EmailSettings:SenderEmail"];
        var senderName = _configuration["EmailSettings:SenderName"] ?? "SynNB";
        var brevoApiKey = _configuration["EmailSettings:BrevoApiKey"];
        var appPassword = _configuration["EmailSettings:AppPassword"];

        if (string.IsNullOrWhiteSpace(senderEmail))
        {
            throw new InvalidOperationException(
                "EmailSettings:SenderEmail yapılandırılmamış.");
        }

        if (!string.IsNullOrWhiteSpace(brevoApiKey))
        {
            await SendViaBrevoAsync(
                brevoApiKey, senderEmail, senderName, recipient, subject, body);
            return;
        }

        if (string.IsNullOrWhiteSpace(appPassword))
        {
            throw new InvalidOperationException(
                "E-posta ayarları eksik: EmailSettings:BrevoApiKey veya " +
                "EmailSettings:AppPassword tanımlanmalı.");
        }

        await SendViaGmailSmtpAsync(
            senderEmail, senderName, appPassword, recipient, subject, body);
    }

    private async Task SendViaBrevoAsync(
        string apiKey,
        string senderEmail,
        string senderName,
        string recipient,
        string subject,
        string body)
    {
        var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(20);

        using var request = new HttpRequestMessage(
            HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
        request.Headers.Add("api-key", apiKey);
        request.Content = JsonContent.Create(new
        {
            sender = new { email = senderEmail, name = senderName },
            to = new[] { new { email = recipient } },
            subject,
            htmlContent = body
        });

        using var response = await client.SendAsync(request);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException(
                $"Brevo e-posta gönderimi başarısız ({(int)response.StatusCode}): {error}");
        }
    }

    private static async Task SendViaGmailSmtpAsync(
        string senderEmail,
        string senderName,
        string appPassword,
        string recipient,
        string subject,
        string body)
    {
        using var message = new MailMessage();
        message.From = new MailAddress(senderEmail, senderName);
        message.To.Add(recipient);
        message.Subject = subject;
        message.Body = body;
        message.IsBodyHtml = true;

        using var smtp = new SmtpClient("smtp.gmail.com", 587)
        {
            EnableSsl = true,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(senderEmail, appPassword)
        };

        // Without a timeout a blocked SMTP port hangs the request for minutes.
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await smtp.SendMailAsync(message, cts.Token);
    }
}
