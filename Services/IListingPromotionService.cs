namespace AutoVerifyMVC.Services;

public interface IListingPromotionService
{
    Task<PromotionPurchaseResult> PurchaseAsync(int listingId, string sellerId, CancellationToken cancellationToken = default);
}

public sealed record PromotionPurchaseResult(bool Succeeded, string Message, decimal? Fee = null);
