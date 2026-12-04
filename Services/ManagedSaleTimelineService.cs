using AutoVerifyMVC.Data;
using AutoVerifyMVC.Models;
using Microsoft.EntityFrameworkCore;

namespace AutoVerifyMVC.Services;

public sealed class ManagedSaleTimelineService(
    IServiceScopeFactory scopeFactory,
    ILogger<ManagedSaleTimelineService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await ProcessAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception) { logger.LogError(exception, "Managed-sale timeline processing failed."); }
            try { await timer.WaitForNextTickAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }

    private async Task ProcessAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();
        var now = DateTime.UtcNow;
        var extension = await db.ManagedSaleCases
            .Where(item => item.Status == "ActiveMarketing" && item.MarketingStartedAtUtc <= now.AddDays(-30))
            .ToListAsync(cancellationToken);
        foreach (var item in extension)
        {
            var previousStatus = item.Status;
            item.Status = "ExtendedFreePeriod";
            item.FreeExtensionStartedAtUtc = item.MarketingStartedAtUtc!.Value.AddDays(30);
            item.LastChangedAtUtc = now;
            db.ManagedSaleActivities.Add(new ManagedSaleActivity { ManagedSaleCaseId = item.Id, EventType = "FreeExtensionStarted", PreviousStatus = previousStatus, NewStatus = item.Status, Reason = "The initial 30-day managed period ended unsold.", CreatedAtUtc = now });
            await notifications.SendAsync(item.SellerId, "ManagedSaleFreeExtensionStarted", "The first 30-day marketing period ended unsold. Your included 15-day free listing and Sell It For Me period has started.", "ManagedSaleCase", item.Id, cancellationToken);
        }

        var expired = await db.ManagedSaleCases
            .Where(item => item.Status == "ExtendedFreePeriod" && item.MandateEndsAtUtc <= now)
            .ToListAsync(cancellationToken);
        foreach (var item in expired)
        {
            var previousStatus = item.Status;
            item.Status = "Unsold";
            item.SettlementStatus = "CompanyBearsInspectionExpense";
            item.LastChangedAtUtc = now;
            db.ManagedSaleActivities.Add(new ManagedSaleActivity { ManagedSaleCaseId = item.Id, EventType = "MandateExpiredUnsold", PreviousStatus = previousStatus, NewStatus = item.Status, Reason = "The 45-day managed mandate ended; AutoVerify bears the recorded inspection expense.", CreatedAtUtc = now });
            await notifications.SendAsync(item.SellerId, "ManagedSaleMandateExpired", "The 45-day managed-sale term ended without a sale. AutoVerify bears the recorded inspection expense under the agreed project rule.", "ManagedSaleCase", item.Id, cancellationToken);
        }
        if (extension.Count + expired.Count > 0)
            await db.SaveChangesAsync(cancellationToken);
    }
}
