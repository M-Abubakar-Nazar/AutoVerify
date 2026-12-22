using AutoVerifyMVC.Data;
using AutoVerifyMVC.Data.Repositories;
using AutoVerifyMVC.Models;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace AutoVerifyMVC.Services;

public sealed class ListingPromotionService(
    ApplicationDbContext dbContext,
    INotificationService notifications,
    ISecurityAuditService audit) : IListingPromotionService
{
    public async Task<PromotionPurchaseResult> PurchaseAsync(
        int listingId, string sellerId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var listing = await dbContext.CarListings
            .FirstOrDefaultAsync(car => car.Id == listingId && car.SellerId == sellerId, cancellationToken);
        if (listing is null)
            return new(false, "This listing does not belong to your seller account.");
        if (listing.Status != "Available")
            return new(false, "Only an available listing can be promoted.");
        if (listing.EngineCapacityCc is null or <= 0)
            return new(false, "Add a valid engine capacity in CC before promoting this listing.");

        var now = DateTime.UtcNow;
        var pendingPromotion = await dbContext.ListingPromotions.FirstOrDefaultAsync(item =>
            item.CarListingId == listingId && item.SellerId == sellerId && item.Status == "PendingPayment", cancellationToken);
        if (pendingPromotion is not null)
            return new(true, $"Promotion order ready. Amount due: PKR {pendingPromotion.Fee:N0}.", pendingPromotion.Fee, pendingPromotion.Id);
        var hasActivePromotion = await dbContext.ListingPromotions.AnyAsync(item =>
            item.CarListingId == listingId && (item.Status == "PendingPayment"
                || item.Status == "Active" && item.StartsAtUtc <= now && item.EndsAtUtc > now),
            cancellationToken);
        if (hasActivePromotion)
            return new(false, "This listing already has an active promotion.");

        var fee = PromotionFeeCalculator.Calculate(listing.EngineCapacityCc.Value);
        var promotion = new ListingPromotion
        {
            CarListingId = listing.Id,
            SellerId = sellerId,
            Fee = fee,
            Status = "PendingPayment",
            StartsAtUtc = now,
            EndsAtUtc = now.AddDays(45),
            CreatedAtUtc = now
        };
        dbContext.ListingPromotions.Add(promotion);
        await dbContext.SaveChangesAsync(cancellationToken);
        await audit.RecordAsync("PromotionPaymentRequired", "Succeeded", sellerId, "ListingPromotion",
            promotion.Id.ToString(), cancellationToken: cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await notifications.SendAsync(sellerId, "PromotionPaymentRequired",
            $"Your PKR {fee:N0} promotion order is ready. Submit a receipt for administrator verification.", "ListingPromotion", promotion.Id,
            cancellationToken);
        return new(true, $"Promotion order created. Amount due: PKR {fee:N0}. Submit your receipt for verification.", fee, promotion.Id);
    }

    public async Task<(bool Succeeded, string Message)> SendExpiryReminderAsync(
        int promotionId, string adminId, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var promotion = await dbContext.ListingPromotions.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == promotionId, cancellationToken);
        if (promotion is null || promotion.Status != "Active" || promotion.EndsAtUtc <= now)
            return (false, "Only an active promotion can receive an expiry reminder.");
        if (promotion.ReminderSentAtUtc is not null)
            return (false, "An expiry reminder has already been sent for this promotion.");
        if (promotion.EndsAtUtc > now.AddDays(2))
            return (false, "Expiry reminders can only be sent within 2 days of promotion expiry.");

        var updated = await dbContext.ListingPromotions
            .Where(item => item.Id == promotionId
                && item.Status == "Active"
                && item.EndsAtUtc > now
                && item.EndsAtUtc <= now.AddDays(2)
                && item.ReminderSentAtUtc == null)
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.ReminderSentAtUtc, now), cancellationToken);
        if (updated != 1)
            return (false, "An expiry reminder has already been sent or this promotion is no longer eligible.");

        await audit.RecordAsync("PromotionExpiryReminderManual", "Succeeded", adminId, "ListingPromotion",
            promotionId.ToString(), cancellationToken: cancellationToken);
        await notifications.SendAsync(promotion.SellerId, "PromotionExpiring",
            "Your promoted vehicle listing expires in 2 days. Renew it to keep its promoted placement.",
            "ListingPromotion", promotion.Id, cancellationToken);
        return (true, "Promotion expiry reminder sent to the seller.");
    }
}
