using System.Globalization;
using Northgate.Domain.Rating;

namespace Northgate.Domain.Quotes;

/// <summary>Decides why a quote needs a second agent's review (R07). Reasons are listed general threshold first.</summary>
public static class QuoteReviewPolicy
{
    public const string HighInsuredValue = "HIGH_INSURED_VALUE";
    public const string HighHazardTrade = "HIGH_HAZARD_TRADE";

    public static IReadOnlyList<ReviewReason> Evaluate(BusinessType type, decimal insuredValue, QuoteReviewOptions options)
    {
        var reasons = new List<ReviewReason>();

        if (insuredValue > options.GeneralThreshold)
            reasons.Add(new ReviewReason(HighInsuredValue, $"Insured values above {Format(options.GeneralThreshold)} require review."));

        if (options.HazardousTrades.Contains(type.ToString()) && insuredValue > options.HazardousThreshold)
            reasons.Add(new ReviewReason(HighHazardTrade,
                $"{RatingConstants.RateFor(type).Name} quotes above {Format(options.HazardousThreshold)} require review (hazardous trade)."));

        return reasons;
    }

    private static string Format(decimal amount) => amount.ToString("N2", CultureInfo.InvariantCulture);
}
