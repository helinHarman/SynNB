
using System.Net;
using System.Net.Mail;

public class EmailService
{
    private readonly IConfiguration _configuration;

    public EmailService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public async Task SendEmailAsync(
        string recipient,
        string subject,
        string body)
    {
        var senderEmail = _configuration[
            "EmailSettings:SenderEmail"];

        var appPassword = _configuration[
            "EmailSettings:AppPassword"];

        if (string.IsNullOrWhiteSpace(senderEmail) ||
            string.IsNullOrWhiteSpace(appPassword))
        {
            throw new InvalidOperationException(
                "Gmail e-posta ayarları yapılandırılmamış.");
        }

        using var message = new MailMessage();
        message.From = new MailAddress(senderEmail);
        message.To.Add(recipient);
        message.Subject = subject;
        message.Body = body;
        message.IsBodyHtml = true;

        using var smtp = new SmtpClient(
            "smtp.gmail.com",
            587)
        {
            EnableSsl = true,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(
                senderEmail,
                appPassword)
        };

        await smtp.SendMailAsync(message);
    }
}
