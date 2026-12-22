using AutoVerifyMVC.Models;

namespace AutoVerifyMVC.Services;

public sealed record InspectionFeeQuote(decimal Fee, string Category)
{
    public decimal SellerPayment => InspectionFeeCalculator.CalculateSellerPayment(Fee);
    public decimal CompanyConcession => InspectionFeeCalculator.CalculateCompanyConcession(Fee);
}

public static class InspectionFeeCalculator
{
    public const decimal SellerPaymentRate = 0.85m;
    public const decimal CompanyConcessionRate = 0.15m;

    private static readonly HashSet<string> GermanMakes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Mercedes", "BMW", "Audi", "Porsche", "Volkswagen"
    };

    public static InspectionFeeQuote Calculate(CarListing vehicle)
    {
        if (vehicle.EngineCapacityCc is not > 0)
            throw new ArgumentException("A valid engine capacity in CC is required to calculate the inspection fee.", nameof(vehicle));

        return Calculate(vehicle.EngineCapacityCc.Value, vehicle.Make, vehicle.IsImported,
            vehicle.IsFourWheelDrive, vehicle.IsHighEndCategory, vehicle.IsElectricVehicle);
    }

    public static InspectionFeeQuote Calculate(int engineCapacityCc, string make,
        bool isImported, bool isFourWheelDrive, bool isHighEndCategory, bool isElectricVehicle)
    {
        if (engineCapacityCc <= 0)
            throw new ArgumentOutOfRangeException(nameof(engineCapacityCc));

        var special = new List<string>();
        if (GermanMakes.Contains(make.Trim())) special.Add("German");
        if (isImported) special.Add("Imported");
        if (isFourWheelDrive) special.Add("4x4");
        if (isHighEndCategory) special.Add("High-end");
        if (isElectricVehicle) special.Add("EV");

        if (special.Count > 0)
            return new InspectionFeeQuote(7_000m, string.Join(" / ", special));

        return engineCapacityCc <= 2_000
            ? new InspectionFeeQuote(5_000m, "Normal vehicle up to 2,000 CC")
            : new InspectionFeeQuote(6_000m, "Normal vehicle above 2,000 CC");
    }

    public static decimal CalculateSellerPayment(decimal fullFee) =>
        decimal.Round(fullFee * SellerPaymentRate, 2, MidpointRounding.AwayFromZero);

    public static decimal CalculateCompanyConcession(decimal fullFee) =>
        decimal.Round(fullFee * CompanyConcessionRate, 2, MidpointRounding.AwayFromZero);
}
