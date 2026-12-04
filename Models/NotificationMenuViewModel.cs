namespace AutoVerifyMVC.Models;

public sealed class NotificationMenuViewModel
{
    public IReadOnlyList<AppNotification> Latest { get; init; } = [];
    public int UnreadCount { get; init; }
}
