namespace AutoVerifyMVC.Models;

public enum PublicListingTier
{
    ManagedSale = 0,
    PaidPromotion = 1,
    Ordinary = 2
}

public static class PublicListingRanking
{
    public const string ActiveMarketingStatus = "ActiveMarketing";
    public const string ExtendedFreePeriodStatus = "ExtendedFreePeriod";
    public const string ActivePromotionStatus = "Active";
    public const string SuccessfulPromotionPaymentStatus = "Successful";

    public static readonly IReadOnlySet<string> ManagedSaleStatuses = new HashSet<string>(StringComparer.Ordinal)
    {
        ActiveMarketingStatus,
        ExtendedFreePeriodStatus
    };

    public static string ManagedSaleStatusesSql => string.Join(", ", ManagedSaleStatuses.Select(status => $"N'{status}'"));

    public static string PriorityOrderExpression =>
        $"CASE WHEN activeManagedSale.Id IS NOT NULL THEN {(int)PublicListingTier.ManagedSale} " +
        $"WHEN activePromotion.Id IS NOT NULL THEN {(int)PublicListingTier.PaidPromotion} " +
        $"ELSE {(int)PublicListingTier.Ordinary} END";

    public static PublicListingTier GetTier(bool hasEligibleManagedSale, bool hasActivePaidPromotion) =>
        hasEligibleManagedSale ? PublicListingTier.ManagedSale :
        hasActivePaidPromotion ? PublicListingTier.PaidPromotion : PublicListingTier.Ordinary;

    public static bool IsEligibleManagedSaleStatus(string? status) =>
        status is ActiveMarketingStatus or ExtendedFreePeriodStatus;

    public static bool IsActivePaidPromotion(
        string? status, DateTime startsAtUtc, DateTime endsAtUtc, bool hasSuccessfulPayment, DateTime nowUtc) =>
        status == ActivePromotionStatus && startsAtUtc <= nowUtc && endsAtUtc > nowUtc && hasSuccessfulPayment;
}
