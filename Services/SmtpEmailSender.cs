using System.Net;
using System.Net.Mail;
using DemoMVC1.Models;
using Microsoft.Extensions.Options;

namespace DemoMVC1.Services
{
    public class SmtpEmailSender(
        IOptions<SmtpSettings> settings,
        ILogger<SmtpEmailSender> logger) : IAppEmailSender
    {
        private readonly SmtpSettings _settings = settings.Value;

        public async Task<bool> SendEmailAsync(
            string email,
            string subject,
            string htmlMessage)
        {
            if (string.IsNullOrWhiteSpace(_settings.Password))
            {
                logger.LogWarning(
                    "SMTP password is not configured. Email was not sent to {Email}.",
                    email);
                return false;
            }

            try
            {
                using var message = new MailMessage
                {
                    From = new MailAddress(
                        _settings.SenderEmail,
                        _settings.SenderName),
                    Subject = subject,
                    Body = htmlMessage,
                    IsBodyHtml = true
                };
                message.To.Add(email);

                using var client = new SmtpClient(_settings.Host, _settings.Port)
                {
                    EnableSsl = _settings.EnableSsl,
                    Credentials = new NetworkCredential(
                        _settings.SenderEmail,
                        _settings.Password)
                };

                await client.SendMailAsync(message);
                logger.LogInformation("Email sent to {Email}: {Subject}", email, subject);
                return true;
            }
            catch (SmtpException exception)
            {
                logger.LogError(
                    exception,
                    "Could not send email to {Email}: {Subject}",
                    email,
                    subject);
                return false;
            }
        }
    }
}
