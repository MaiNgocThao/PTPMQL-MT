namespace DemoMVC1.Services
{
    public interface IAppEmailSender
    {
        Task<bool> SendEmailAsync(string email, string subject, string htmlMessage);
    }
}
