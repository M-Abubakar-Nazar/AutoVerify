namespace AutoVerifyMVC.Services;

public static class PromotionFeeCalculator
{
    public static decimal Calculate(int engineCapacityCc) => engineCapacityCc switch
    {
        <= 0 => throw new ArgumentOutOfRangeException(nameof(engineCapacityCc), "Engine capacity must be greater than zero."),
        <= 800 => 500m,
        <= 2000 => 1_000m,
        _ => 1_500m
    };
}
