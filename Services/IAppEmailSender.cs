namespace AutoVerifyMVC.Services;

public interface IAppEmailSender
{
    Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken cancellationToken = default);
}
