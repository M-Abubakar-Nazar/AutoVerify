using AutoVerifyMVC.Models;
using AutoVerifyMVC.Services;
using AutoVerifyMVC.Data;
using Xunit;

namespace AutoVerifyMVC.Tests;

public class PricingBoundaryTests
{
    [Theory]
    [InlineData(800, 500)]
    [InlineData(801, 1000)]
    [InlineData(2000, 1000)]
    [InlineData(2001, 1500)]
    public void Promotion_fee_uses_final_cc_bands(int engineCc, decimal expectedFee) =>
        Assert.Equal(expectedFee, PromotionFeeCalculator.Calculate(engineCc));

    [Theory]
    [InlineData(1, 5000)]
    [InlineData(2000, 5000)]
    [InlineData(2001, 6000)]
    [InlineData(10000, 6000)]
    public void Normal_inspection_fee_uses_final_cc_bands(int engineCc, decimal expectedFee)
    {
        var quote = InspectionFeeCalculator.Calculate(engineCc, "Toyota", false, false, false, false);
        Assert.Equal(expectedFee, quote.Fee);
    }

    [Theory]
    [InlineData("Mercedes")]
    [InlineData("BMW")]
    [InlineData("Audi")]
    [InlineData("Porsche")]
    [InlineData("Volkswagen")]
    public void German_make_is_always_special(string make)
    {
        var quote = InspectionFeeCalculator.Calculate(800, make, false, false, false, false);
        Assert.Equal(7_000m, quote.Fee);
    }

    [Theory]
    [InlineData(true, false, false, false, false)]
    [InlineData(false, true, false, false, false)]
    [InlineData(false, false, true, false, false)]
    [InlineData(false, false, false, true, false)]
    [InlineData(false, false, false, false, true)]
    [InlineData(true, true, true, true, true)]
    public void Special_vehicle_flags_apply_one_seven_thousand_fee(
        bool isImported, bool isFourWheelDrive, bool isHighEnd, bool isElectric, bool includeAll)
    {
        if (includeAll)
            (isImported, isFourWheelDrive, isHighEnd, isElectric) = (true, true, true, true);

        var listing = new CarListing
        {
            EngineCapacityCc = 2_700,
            Make = "Toyota",
            IsImported = isImported,
            IsFourWheelDrive = isFourWheelDrive,
            IsHighEndCategory = isHighEnd,
            IsElectricVehicle = isElectric
        };

        Assert.Equal(7_000m, InspectionFeeCalculator.Calculate(listing).Fee);
    }

    [Fact]
    public void Sportage_seed_is_classified_as_four_wheel_drive()
    {
        var sportage = Assert.Single(CarDataSeeder.DemoCars, car => car.SeedKey == "demo-sportage-2021");

        Assert.True(sportage.IsFourWheelDrive);
        Assert.False(sportage.IsImported);
        var engineCc = CarDataSeeder.ParseExplicitEngineCapacity(sportage.Engine);
        Assert.Equal(2_000, engineCc);
        Assert.Equal(7_000m, InspectionFeeCalculator.Calculate(engineCc!.Value, sportage.Make,
            sportage.IsImported, sportage.IsFourWheelDrive, sportage.IsHighEndCategory,
            sportage.IsElectricVehicle).Fee);
    }

    [Fact]
    public void Land_cruiser_seed_is_classified_as_imported_and_four_wheel_drive()
    {
        var landCruiser = Assert.Single(CarDataSeeder.DemoCars, car => car.SeedKey == "demo-land-cruiser-2020");

        Assert.True(landCruiser.IsImported);
        Assert.True(landCruiser.IsFourWheelDrive);
        var engineCc = CarDataSeeder.ParseExplicitEngineCapacity(landCruiser.Engine);
        Assert.Equal(2_700, engineCc);
        Assert.Equal(7_000m, InspectionFeeCalculator.Calculate(engineCc!.Value, landCruiser.Make,
            landCruiser.IsImported, landCruiser.IsFourWheelDrive, landCruiser.IsHighEndCategory,
            landCruiser.IsElectricVehicle).Fee);
    }

    [Theory]
    [InlineData(2000, "Toyota", false, false, false, false, 5000)]
    [InlineData(2001, "Toyota", false, false, false, false, 6000)]
    [InlineData(2700, "Toyota", true, false, false, false, 7000)]
    [InlineData(2000, "Kia", false, true, false, false, 7000)]
    [InlineData(1600, "Toyota", false, false, true, false, 7000)]
    [InlineData(1600, "Toyota", false, false, false, true, 7000)]
    public void Quote_contains_centralized_seller_and_company_split(
        int engineCc, string make, bool isImported, bool isFourWheelDrive,
        bool isHighEnd, bool isElectric, decimal expectedFullFee)
    {
        var quote = InspectionFeeCalculator.Calculate(
            engineCc, make, isImported, isFourWheelDrive, isHighEnd, isElectric);

        Assert.Equal(expectedFullFee, quote.Fee);
        Assert.Equal(decimal.Round(expectedFullFee * 0.85m, 2), quote.SellerPayment);
        Assert.Equal(decimal.Round(expectedFullFee * 0.15m, 2), quote.CompanyConcession);
        Assert.Equal(expectedFullFee, quote.SellerPayment + quote.CompanyConcession);
    }

    [Theory]
    [InlineData(1_000_000, 0.015, 15_000)]
    [InlineData(2_999_999, 0.015, 44_999.99)]
    [InlineData(3_000_000, 0.015, 45_000)]
    [InlineData(3_000_001, 0.01, 30_000.01)]
    [InlineData(7_999_999, 0.01, 79_999.99)]
    [InlineData(8_000_000, 0.01, 80_000)]
    [InlineData(8_000_001, 0.0075, 60_000.01)]
    public void Commission_uses_whole_price_rate_and_exact_tier_boundaries(
        decimal salePrice, decimal expectedRate, decimal expectedPercentageCommission)
    {
        var quote = ManagedSaleCommissionCalculator.Calculate(salePrice, 5_000m);

        Assert.Equal(expectedRate, quote.Rate);
        Assert.Equal(expectedPercentageCommission, quote.PercentageCommission);
    }

    [Theory]
    [InlineData(100_000, 7_000, 22_000, 78_000)]
    [InlineData(1_000_000, 5_000, 20_000, 980_000)]
    [InlineData(3_000_000, 7_000, 45_000, 2_955_000)]
    [InlineData(3_000_001, 7_000, 30_000.01, 2_970_000.99)]
    [InlineData(8_000_000, 7_000, 80_000, 7_920_000)]
    [InlineData(8_000_001, 7_000, 60_000.01, 7_940_000.99)]
    public void Commission_floor_and_payout_use_gross_deduction_formula(
        decimal salePrice, decimal inspectionExpense, decimal expectedDeduction, decimal expectedPayout)
    {
        var quote = ManagedSaleCommissionCalculator.Calculate(salePrice, inspectionExpense);

        Assert.Equal(expectedDeduction, quote.GrossCompanyDeduction);
        Assert.Equal(expectedPayout, quote.SellerNetPayout);
        Assert.Equal(salePrice - quote.GrossCompanyDeduction, quote.SellerNetPayout);
    }

    [Theory]
    [InlineData(1_000_000, 1_040_000, 1_050_000)]
    [InlineData(3_000_000, 3_120_000, 3_150_000)]
    public void Asking_price_guide_is_four_to_five_percent_above_market(
        decimal marketValue, decimal expectedMinimum, decimal expectedMaximum)
    {
        var guide = ManagedSalePricingRules.CalculateSuggestedAskingPriceRange(marketValue);

        Assert.Equal(expectedMinimum, guide.Minimum);
        Assert.Equal(expectedMaximum, guide.Maximum);
    }

    [Theory]
    [InlineData("IndependentSale", 5_000, 35_000)]
    [InlineData("IndependentSale", 6_000, 36_000)]
    [InlineData("IndependentSale", 7_000, 37_000)]
    [InlineData("VoluntaryCancellation", 5_000, 15_000)]
    [InlineData("VoluntaryCancellation", 6_000, 16_000)]
    [InlineData("VoluntaryCancellation", 7_000, 17_000)]
    public void Closure_charge_uses_one_penalty_for_the_selected_event(
        string eventType, decimal inspectionFee, decimal expectedCharge) =>
        Assert.Equal(expectedCharge,
            ManagedSalePricingRules.CalculateClosureCharge(eventType, inspectionFee));

    [Fact]
    public void Agreement_penalty_labels_match_shared_pricing_rules()
    {
        var english = ManagedSalePricingRules.SynchronizeAgreementPenaltyAmounts(ManagedSaleAgreement.English);
        var urdu = ManagedSalePricingRules.SynchronizeAgreementPenaltyAmounts(ManagedSaleAgreement.Urdu);

        Assert.Contains($"PKR {ManagedSalePricingRules.IndependentSalePenaltyLabel}", english);
        Assert.Contains($"PKR {ManagedSalePricingRules.VoluntaryCancellationPenaltyLabel}", english);
        Assert.Contains(ManagedSalePricingRules.IndependentSalePenaltyLabel, urdu);
        Assert.Contains(ManagedSalePricingRules.VoluntaryCancellationPenaltyLabel, urdu);
    }
}
