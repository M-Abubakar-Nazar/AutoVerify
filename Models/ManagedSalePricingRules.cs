using System.Globalization;

namespace AutoVerifyMVC.Models;

public static class ManagedSalePricingRules
{
    public const decimal IndependentSalePenalty = 30_000m;
    public const decimal VoluntaryCancellationPenalty = 10_000m;

    public static string IndependentSalePenaltyLabel => FormatAmount(IndependentSalePenalty);
    public static string VoluntaryCancellationPenaltyLabel => FormatAmount(VoluntaryCancellationPenalty);

    public static (decimal Minimum, decimal Maximum) CalculateSuggestedAskingPriceRange(decimal marketValue)
    {
        if (marketValue <= 0)
            throw new ArgumentOutOfRangeException(nameof(marketValue));

        return (decimal.Round(marketValue * 1.04m, 2), decimal.Round(marketValue * 1.05m, 2));
    }

    public static decimal CalculateClosureCharge(string eventType, decimal inspectionFee)
    {
        if (inspectionFee < 0)
            throw new ArgumentOutOfRangeException(nameof(inspectionFee));

        var penalty = eventType switch
        {
            "IndependentSale" => IndependentSalePenalty,
            "VoluntaryCancellation" => VoluntaryCancellationPenalty,
            _ => throw new ArgumentException("Choose a supported managed-sale closure event.", nameof(eventType))
        };

        return inspectionFee + penalty;
    }

    public static string SynchronizeAgreementPenaltyAmounts(string agreement) => agreement
        .Replace("PKR 30,000", $"PKR {IndependentSalePenaltyLabel}", StringComparison.Ordinal)
        .Replace("PKR 10,000", $"PKR {VoluntaryCancellationPenaltyLabel}", StringComparison.Ordinal)
        .Replace("30,000", IndependentSalePenaltyLabel, StringComparison.Ordinal)
        .Replace("10,000", VoluntaryCancellationPenaltyLabel, StringComparison.Ordinal);

    private static string FormatAmount(decimal amount) => amount.ToString("N0", CultureInfo.InvariantCulture);
}
