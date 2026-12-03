namespace Northgate.Domain.Rating;

public static class PremiumCalculator
{
    public static decimal AnnualPremium(BusinessType type, decimal insuredValue)
    {
        var premium = RatingConstants.RateFor(type).RatePerThousand * insuredValue / 1000m;
        if (insuredValue > RatingConstants.LargeValueThreshold)
            premium *= 1 + RatingConstants.LargeValueLoadingPercent / 100m;
        premium = Math.Max(premium, RatingConstants.MinimumPremium);
        return Money.Round(premium);
    }
}
