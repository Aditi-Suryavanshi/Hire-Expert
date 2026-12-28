using System.Net;
using System.Net.Mail;

namespace HireExpert.Services;

public class EmailService : IEmailService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<EmailService> _logger;

    public EmailService(IConfiguration configuration, ILogger<EmailService> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_configuration["EmailSettings:SmtpHost"]) &&
        !string.IsNullOrWhiteSpace(_configuration["EmailSettings:Username"]) &&
        !string.IsNullOrWhiteSpace(_configuration["EmailSettings:Password"]);

    public async Task<bool> SendEmailAsync(string toEmail, string subject, string htmlBody)
    {
        if (!IsConfigured)
        {
            _logger.LogWarning(
                "SMTP is not configured in EmailSettings. Skipped sending email to {RecipientDomain} with subject '{Subject}'.",
                GetDomainSafe(toEmail),
                subject);
            return false;
        }

        try
        {
            var host = _configuration["EmailSettings:SmtpHost"]!;
            var port = int.TryParse(_configuration["EmailSettings:SmtpPort"], out var p) ? p : 587;
            var enableSsl = !bool.TryParse(_configuration["EmailSettings:EnableSsl"], out var ssl) || ssl;
            var senderEmail = _configuration["EmailSettings:SenderEmail"] ?? "noreply@hireexpert.local";
            var senderName = _configuration["EmailSettings:SenderName"] ?? "HireExpert Recruitment";
            var username = _configuration["EmailSettings:Username"]!;
            var password = _configuration["EmailSettings:Password"]!;

            using var message = new MailMessage
            {
                From = new MailAddress(senderEmail, senderName),
                Subject = subject,
                Body = htmlBody,
                IsBodyHtml = true
            };
            message.To.Add(toEmail);

            using var client = new SmtpClient(host, port)
            {
                EnableSsl = enableSsl,
                Credentials = new NetworkCredential(username, password)
            };

            await client.SendMailAsync(message);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send email to {RecipientDomain}.", GetDomainSafe(toEmail));
            return false;
        }
    }

    private static string GetDomainSafe(string email)
    {
        var at = email.IndexOf('@');
        return at >= 0 && at < email.Length - 1 ? $"***@{email[(at + 1)..]}" : "***";
    }
}
