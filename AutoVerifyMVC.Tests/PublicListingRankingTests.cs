using AutoVerifyMVC.Data.Repositories;
using AutoVerifyMVC.Models;
using Xunit;

namespace AutoVerifyMVC.Tests;

public sealed class PublicListingRankingTests
{
    [Theory]
    [InlineData(false, false, PublicListingTier.Ordinary)]
    [InlineData(false, true, PublicListingTier.PaidPromotion)]
    [InlineData(true, false, PublicListingTier.ManagedSale)]
    [InlineData(true, true, PublicListingTier.ManagedSale)]
    public void Listing_tier_prioritizes_managed_sales_then_paid_promotions(
        bool managedSale, bool activePaidPromotion, PublicListingTier expected) =>
        Assert.Equal(expected, PublicListingRanking.GetTier(managedSale, activePaidPromotion));

    [Theory]
    [InlineData("ActiveMarketing", true)]
    [InlineData("ExtendedFreePeriod", true)]
    [InlineData("EvaluationRequested", false)]
    [InlineData("Unsold", false)]
    [InlineData("Sold", false)]
    public void Only_active_managed_sale_statuses_qualify(string status, bool expected) =>
        Assert.Equal(expected, PublicListingRanking.IsEligibleManagedSaleStatus(status));

    [Fact]
    public void Expired_or_unpaid_promotions_fall_back_to_ordinary_unless_managed()
    {
        var now = DateTime.UtcNow;
        var expiredPaidPromotion = PublicListingRanking.IsActivePaidPromotion(
            PublicListingRanking.ActivePromotionStatus, now.AddDays(-2), now.AddSeconds(-1), true, now);
        var unpaidPromotion = PublicListingRanking.IsActivePaidPromotion(
            PublicListingRanking.ActivePromotionStatus, now.AddDays(-1), now.AddDays(1), false, now);

        Assert.False(expiredPaidPromotion);
        Assert.False(unpaidPromotion);
        Assert.Equal(PublicListingTier.Ordinary, PublicListingRanking.GetTier(false, expiredPaidPromotion));
        Assert.Equal(PublicListingTier.ManagedSale, PublicListingRanking.GetTier(true, expiredPaidPromotion));
    }

    [Fact]
    public void Active_paid_promotion_requires_active_status_current_term_and_successful_payment()
    {
        var now = DateTime.UtcNow;

        Assert.True(PublicListingRanking.IsActivePaidPromotion("Active", now.AddDays(-1), now.AddDays(1), true, now));
        Assert.False(PublicListingRanking.IsActivePaidPromotion("Expired", now.AddDays(-1), now.AddDays(1), true, now));
        Assert.False(PublicListingRanking.IsActivePaidPromotion("Active", now.AddDays(1), now.AddDays(2), true, now));
        Assert.False(PublicListingRanking.IsActivePaidPromotion("Active", now.AddDays(-2), now.AddDays(-1), true, now));
        Assert.False(PublicListingRanking.IsActivePaidPromotion("Active", now.AddDays(-1), now.AddDays(1), false, now));
    }

    [Fact]
    public void Shared_public_query_keeps_filters_paging_and_newest_first_within_priority()
    {
        var sql = CarRepository.PublicListingsSql;

        Assert.Contains("WHERE c.Status = N'Available'", sql);
        Assert.Contains($"m.Status IN ({PublicListingRanking.ManagedSaleStatusesSql})", sql);
        Assert.Contains($"p.Status = N'{PublicListingRanking.ActivePromotionStatus}'", sql);
        Assert.Contains($"pp.Status = N'{PublicListingRanking.SuccessfulPromotionPaymentStatus}'", sql);
        Assert.Contains("p.StartsAtUtc <= SYSUTCDATETIME() AND p.EndsAtUtc > SYSUTCDATETIME()", sql);
        Assert.Contains("@SearchTerm IS NULL", sql);
        Assert.Contains("@MinimumPrice IS NULL", sql);
        Assert.Contains("@MaximumPrice IS NULL", sql);
        Assert.Contains("@FilterMinimumPrice IS NULL", sql);
        Assert.Contains("@FilterMaximumPrice IS NULL", sql);
        Assert.Contains("@MinimumYear IS NULL", sql);
        Assert.Contains("@MaximumYear IS NULL", sql);
        Assert.Contains("@MinimumEngineCc IS NULL", sql);
        Assert.Contains("@MaximumEngineCc IS NULL", sql);
        Assert.Contains("@Location IS NULL", sql);
        Assert.Contains("@FuelType IS NULL", sql);
        Assert.Contains("@Transmission IS NULL", sql);
        Assert.Contains("@IsImported IS NULL", sql);
        Assert.Contains($"ORDER BY {PublicListingRanking.PriorityOrderExpression}, c.CreatedAtUtc DESC, c.Id", sql);
        Assert.Contains("OFFSET @Skip ROWS FETCH NEXT @PageSize ROWS ONLY", sql);
    }

    [Theory]
    [InlineData(-10, 0, 0, 1)]
    [InlineData(4, 6, 4, 6)]
    [InlineData(2, 1000, 2, 100)]
    [InlineData(3, -5, 3, 1)]
    public void Pagination_keeps_existing_skip_and_take_bounds(int skip, int take, int expectedSkip, int expectedTake)
    {
        var page = CarRepository.NormalizePage(skip, take);
        Assert.Equal((expectedSkip, expectedTake), page);
    }
}
