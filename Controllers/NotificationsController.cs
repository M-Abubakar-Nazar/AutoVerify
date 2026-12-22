using AutoVerifyMVC.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace AutoVerifyMVC.Controllers;

[Authorize]
public sealed class NotificationsController(ApplicationDbContext dbContext) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Forbid();

        var items = await dbContext.Notifications.AsNoTracking()
            .Where(item => item.RecipientId == userId)
            .OrderByDescending(item => item.CreatedAtUtc)
            .Take(100)
            .ToListAsync(cancellationToken);
        return View(items);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Forbid();

        var now = DateTime.UtcNow;
        await dbContext.Notifications
            .Where(item => item.RecipientId == userId && item.ReadAtUtc == null)
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.ReadAtUtc, now), cancellationToken);

        var destination = Request.Headers.Referer.FirstOrDefault() is { } referer
            && Uri.TryCreate(referer, UriKind.Absolute, out var uri)
            && string.Equals(uri.Authority, Request.Host.Value, StringComparison.OrdinalIgnoreCase)
            && Url.IsLocalUrl(uri.PathAndQuery)
            ? uri.PathAndQuery
            : Url.Action("Index", "Dashboard")!;
        return LocalRedirect(destination);
    }
}
