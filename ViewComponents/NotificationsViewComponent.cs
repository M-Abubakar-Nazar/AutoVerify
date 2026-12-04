using AutoVerifyMVC.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace AutoVerifyMVC.ViewComponents;

public sealed class NotificationsViewComponent(ApplicationDbContext dbContext) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var userId = HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Content(string.Empty);

        var notifications = await dbContext.Notifications.AsNoTracking()
            .Where(item => item.RecipientId == userId)
            .OrderByDescending(item => item.CreatedAtUtc)
            .Take(10)
            .ToListAsync();
        var unreadCount = await dbContext.Notifications.CountAsync(
            item => item.RecipientId == userId && item.ReadAtUtc == null);
        return View(new AutoVerifyMVC.Models.NotificationMenuViewModel
        {
            Latest = notifications,
            UnreadCount = unreadCount
        });
    }
}
