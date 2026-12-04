using AutoVerifyMVC.Data;
using AutoVerifyMVC.Hubs;
using AutoVerifyMVC.Models;
using Microsoft.AspNetCore.SignalR;

namespace AutoVerifyMVC.Services;

public sealed class NotificationService(
    ApplicationDbContext dbContext,
    IHubContext<NotificationHub> hubContext,
    ILogger<NotificationService> logger) : INotificationService
{
    public async Task SendAsync(string recipientId, string eventType, string message,
        string? relatedEntity = null, int? relatedEntityId = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(recipientId)) return;

        var notification = new AppNotification
        {
            RecipientId = recipientId,
            EventType = eventType,
            Message = message,
            RelatedEntity = relatedEntity,
            RelatedEntityId = relatedEntityId,
            CreatedAtUtc = DateTime.UtcNow
        };

        dbContext.Notifications.Add(notification);
        await dbContext.SaveChangesAsync(cancellationToken);
        try
        {
            await hubContext.Clients.User(recipientId).SendAsync("notificationReceived", new
            {
                notification.Id,
                notification.EventType,
                notification.Message,
                notification.CreatedAtUtc
            }, cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not push notification {NotificationId} to user {RecipientId}.",
                notification.Id, recipientId);
        }
    }
}
