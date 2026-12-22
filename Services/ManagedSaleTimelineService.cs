using AutoVerifyMVC.Data;
using AutoVerifyMVC.Data.Repositories;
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
            try { await ProcessAsync(cancellationToken: stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception) { logger.LogError(exception, "Managed-sale timeline processing failed."); }
            try { await timer.WaitForNextTickAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }

    public async Task ProcessAsync(DateTime? utcNow = null, CancellationToken cancellationToken = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();
        var now = utcNow ?? DateTime.UtcNow;

        var reminderCandidates = await db.ManagedSaleCases
            .Include(item => item.CarListing)
            .Include(item => item.Activities)
            .Where(item => item.Status == "ActiveMarketing"
                && item.CarListing.Status != "Sold"
                && item.MarketingStartedAtUtc != null
                && item.MarketingStartedAtUtc <= now.AddDays(-28)
                && item.MarketingStartedAtUtc > now.AddDays(-30))
            .ToListAsync(cancellationToken);

        var remindersSent = 0;
        foreach (var item in reminderCandidates)
        {
            if (item.Activities.Any(a => a.EventType is "Day28ExtensionReminderSent" or "ExtensionAccepted" or "ExtensionDeclined"))
                continue;

            var deadlineLocal = PakistanTime.ToPakistanTime(item.MarketingStartedAtUtc!.Value.AddDays(30)).ToString("MMM d, yyyy h:mm tt");
            db.ManagedSaleActivities.Add(new ManagedSaleActivity
            {
                ManagedSaleCaseId = item.Id,
                EventType = "Day28ExtensionReminderSent",
                PreviousStatus = item.Status,
                NewStatus = item.Status,
                Reason = $"Day 28 reminder sent: initial 30-day period ends on {deadlineLocal} PKT; seller may accept or decline an additional 15 days.",
                CreatedAtUtc = now
            });
            await notifications.SendAsync(
                item.SellerId,
                "ManagedSaleDay28Reminder",
                $"Your 30-day Sell It For Me period ends on {deadlineLocal} PKT. If your vehicle remains unsold, you can choose an additional 15 days of free listing with Sell It For Me access from your Seller Dashboard.",
                "ManagedSaleCase",
                item.Id,
                cancellationToken);
            remindersSent++;
        }

        var boundaryCandidates = await db.ManagedSaleCases
            .Include(item => item.CarListing)
            .Include(item => item.Activities)
            .Where(item => item.Status == "ActiveMarketing"
                && item.CarListing.Status != "Sold"
                && item.MarketingStartedAtUtc != null
                && item.MarketingStartedAtUtc <= now.AddDays(-30))
            .ToListAsync(cancellationToken);

        var boundaryTransitions = 0;
        var listingCacheInvalidated = false;
        foreach (var item in boundaryCandidates)
        {
            var previousStatus = item.Status;
            var started = item.MarketingStartedAtUtc!.Value;
            var accepted = item.Activities.Any(a => a.EventType == "ExtensionAccepted")
                && !item.Activities.Any(a => a.EventType == "FreeExtensionStarted")
                && item.FreeExtensionStartedAtUtc is null;

            if (accepted)
            {
                item.Status = "ExtendedFreePeriod";
                item.FreeExtensionStartedAtUtc = started.AddDays(30);
                item.MandateEndsAtUtc = started.AddDays(45);
                item.LastChangedAtUtc = now;
                db.ManagedSaleActivities.Add(new ManagedSaleActivity
                {
                    ManagedSaleCaseId = item.Id,
                    EventType = "FreeExtensionStarted",
                    PreviousStatus = previousStatus,
                    NewStatus = item.Status,
                    Reason = "The initial 30-day managed period ended unsold and the seller-accepted 15-day free extension started.",
                    CreatedAtUtc = now
                });
                await notifications.SendAsync(
                    item.SellerId,
                    "ManagedSaleFreeExtensionStarted",
                    "The initial 30-day marketing period ended unsold. Your accepted 15-day free listing and Sell It For Me extension has started.",
                    "ManagedSaleCase",
                    item.Id,
                    cancellationToken);
            }
            else
            {
                var declined = item.Activities.Any(a => a.EventType == "ExtensionDeclined");
                item.Status = "Unsold";
                item.MandateEndsAtUtc = started.AddDays(30);
                item.SettlementStatus = "CompanyBearsInspectionExpense";
                item.LastChangedAtUtc = now;
                db.ManagedSaleActivities.Add(new ManagedSaleActivity
                {
                    ManagedSaleCaseId = item.Id,
                    EventType = "MandateExpiredUnsold",
                    PreviousStatus = previousStatus,
                    NewStatus = item.Status,
                    Reason = declined
                        ? "Seller declined the 15-day extension; managed mandate ended at the 30-day boundary."
                        : "The initial 30-day managed period ended without extension acceptance.",
                    CreatedAtUtc = now
                });
                await notifications.SendAsync(
                    item.SellerId,
                    "ManagedSaleMandateExpired",
                    "Your 30-day managed-sale period ended without an active extension. AutoVerify bears the recorded inspection expense under the agreed project rule.",
                    "ManagedSaleCase",
                    item.Id,
                    cancellationToken);
                listingCacheInvalidated = true;
            }
            boundaryTransitions++;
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
            db.ManagedSaleActivities.Add(new ManagedSaleActivity
            {
                ManagedSaleCaseId = item.Id,
                EventType = "MandateExpiredUnsold",
                PreviousStatus = previousStatus,
                NewStatus = item.Status,
                Reason = "The 45-day managed mandate ended; AutoVerify bears the recorded inspection expense.",
                CreatedAtUtc = now
            });
            await notifications.SendAsync(
                item.SellerId,
                "ManagedSaleMandateExpired",
                "The 45-day managed-sale term ended without a sale. AutoVerify bears the recorded inspection expense under the agreed project rule.",
                "ManagedSaleCase",
                item.Id,
                cancellationToken);
            listingCacheInvalidated = true;
        }

        if (remindersSent + boundaryTransitions + expired.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            if (listingCacheInvalidated) CarRepository.InvalidatePublicListings();
        }
    }
}
