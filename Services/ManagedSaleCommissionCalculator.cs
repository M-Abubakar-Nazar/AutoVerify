namespace AutoVerifyMVC.Services;

public sealed record ManagedSaleCommissionQuote(
    decimal SalePrice, decimal Rate, decimal PercentageCommission,
    decimal InspectionExpense, decimal GrossCompanyDeduction, decimal SellerNetPayout);

public static class ManagedSaleCommissionCalculator
{
    public static ManagedSaleCommissionQuote Calculate(decimal salePrice, decimal inspectionExpense)
    {
        if (salePrice <= 0) throw new ArgumentOutOfRangeException(nameof(salePrice));
        if (inspectionExpense < 0) throw new ArgumentOutOfRangeException(nameof(inspectionExpense));
        var rate = salePrice <= 3_000_000m ? 0.015m
            : salePrice <= 8_000_000m ? 0.01m : 0.0075m;
        var percentage = decimal.Round(salePrice * rate, 2, MidpointRounding.AwayFromZero);
        var deduction = Math.Max(percentage, inspectionExpense + 15_000m);
        return new(salePrice, rate, percentage, inspectionExpense, deduction, salePrice - deduction);
    }
}
