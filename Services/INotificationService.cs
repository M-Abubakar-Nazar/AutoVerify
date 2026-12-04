namespace AutoVerifyMVC.Services;

public interface INotificationService
{
    Task SendAsync(string recipientId, string eventType, string message,
        string? relatedEntity = null, int? relatedEntityId = null,
        CancellationToken cancellationToken = default);
}
