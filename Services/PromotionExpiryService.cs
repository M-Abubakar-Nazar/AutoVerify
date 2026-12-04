using AutoVerifyMVC.Data;
using Microsoft.EntityFrameworkCore;

namespace AutoVerifyMVC.Services;

public sealed class PromotionExpiryService(
    IServiceScopeFactory scopeFactory,
    ILogger<PromotionExpiryService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try
            {
                await ProcessPromotionsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Promotion expiry processing failed.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ProcessPromotionsAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var now = DateTime.UtcNow;
        var expired = await dbContext.ListingPromotions
            .Where(item => item.Status == "Active" && item.EndsAtUtc <= now)
            .ToListAsync(cancellationToken);
        foreach (var promotion in expired) promotion.Status = "Expired";

        var reminders = await dbContext.ListingPromotions
            .Where(item => item.Status == "Active" && item.ReminderSentAtUtc == null
                && item.EndsAtUtc > now && item.EndsAtUtc <= now.AddDays(2))
            .ToListAsync(cancellationToken);
        if (reminders.Count == 0 && expired.Count == 0) return;

        foreach (var promotion in reminders)
            promotion.ReminderSentAtUtc = now;
        await dbContext.SaveChangesAsync(cancellationToken);

        var audit = scope.ServiceProvider.GetRequiredService<ISecurityAuditService>();
        foreach (var promotion in expired)
            await audit.RecordAsync("PromotionExpired", "Succeeded", null, "ListingPromotion", promotion.Id.ToString(), cancellationToken: cancellationToken);
        foreach (var promotion in reminders)
            await audit.RecordAsync("PromotionExpiryReminder", "Succeeded", null, "ListingPromotion", promotion.Id.ToString(), cancellationToken: cancellationToken);
        if (expired.Count > 0) Data.Repositories.CarRepository.InvalidatePublicListings();

        var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();
        foreach (var promotion in reminders)
        {
            await notifications.SendAsync(promotion.SellerId, "PromotionExpiring",
                "Your promoted vehicle listing expires in 2 days. Renew it to keep its promoted placement.",
                "ListingPromotion", promotion.Id, cancellationToken);
        }
    }
}
