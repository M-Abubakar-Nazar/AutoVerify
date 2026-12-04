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
        var hasActivePromotion = await dbContext.ListingPromotions.AnyAsync(item =>
            item.CarListingId == listingId && item.Status == "Active" && item.StartsAtUtc <= now && item.EndsAtUtc > now,
            cancellationToken);
        if (hasActivePromotion)
            return new(false, "This listing already has an active promotion.");

        var fee = PromotionFeeCalculator.Calculate(listing.EngineCapacityCc.Value);
        var promotion = new ListingPromotion
        {
            CarListingId = listing.Id,
            SellerId = sellerId,
            Fee = fee,
            Status = "Active",
            StartsAtUtc = now,
            EndsAtUtc = now.AddDays(45),
            CreatedAtUtc = now
        };
        dbContext.ListingPromotions.Add(promotion);
        dbContext.PromotionPayments.Add(new PromotionPayment
        {
            ListingPromotion = promotion,
            Status = "Successful",
            PaymentMethod = "Simulated",
            Amount = fee,
            CreatedAtUtc = now
        });
        await dbContext.SaveChangesAsync(cancellationToken);
        await audit.RecordAsync("PromotionPurchased", "Succeeded", sellerId, "ListingPromotion",
            promotion.Id.ToString(), cancellationToken: cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        CarRepository.InvalidatePublicListings();
        await notifications.SendAsync(sellerId, "PromotionPurchased",
            "Your vehicle is promoted in AutoVerify search for 45 days.", "ListingPromotion", promotion.Id,
            cancellationToken);
        return new(true, $"Promotion activated for 45 days. Simulated payment recorded: PKR {fee:N0}.", fee);
    }
}
