namespace AutoVerifyMVC.Services;

public interface IListingPromotionService
{
    Task<PromotionPurchaseResult> PurchaseAsync(int listingId, string sellerId, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Message)> SendExpiryReminderAsync(int promotionId, string adminId, CancellationToken cancellationToken = default);
}

public sealed record PromotionPurchaseResult(bool Succeeded, string Message, decimal? Fee = null, int? PromotionId = null);
