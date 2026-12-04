using AutoVerifyMVC.Data;
using AutoVerifyMVC.Models;
using Microsoft.EntityFrameworkCore;

namespace AutoVerifyMVC.Services;

public sealed class InspectionRequestExpiryService(
    IServiceScopeFactory scopeFactory,
    ILogger<InspectionRequestExpiryService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try
            {
                await ExpireUnansweredRequestsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Inspection request expiry processing failed.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ExpireUnansweredRequestsAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var now = DateTime.UtcNow;
        var requests = await dbContext.CarInquiries
            .Include(item => item.CarListing)
            .Where(item => item.RequestType == "Buyer" && item.Status == "AwaitingSellerDecision"
                && item.SellerDecisionDueAtUtc <= now)
            .ToListAsync(cancellationToken);
        if (requests.Count == 0) return;

        foreach (var request in requests)
        {
            request.Status = "Expired";
            request.SellerDecision = "Expired";
        }
        await dbContext.SaveChangesAsync(cancellationToken);

        var audit = scope.ServiceProvider.GetRequiredService<ISecurityAuditService>();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();
        foreach (var request in requests)
        {
            await audit.RecordAsync("InspectionRequestExpired", "Succeeded", null, "CarInquiry",
                request.Id.ToString(), cancellationToken: cancellationToken);
            await notifications.SendAsync(request.BuyerId, "InspectionRequestExpired",
                "The seller did not respond within 3 days. Your inspection request expired.",
                "CarInquiry", request.Id, cancellationToken);
            if (!string.IsNullOrEmpty(request.CarListing.SellerId))
                await notifications.SendAsync(request.CarListing.SellerId, "InspectionRequestExpired",
                    "A buyer inspection request expired after 3 days without a response.",
                    "CarInquiry", request.Id, cancellationToken);
        }
    }
}
