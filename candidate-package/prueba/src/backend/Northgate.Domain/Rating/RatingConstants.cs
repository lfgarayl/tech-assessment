namespace Northgate.Domain.Rating;

/// <summary>Rating constants from the statement. Constants only; the calculator lives elsewhere.</summary>
public static class RatingConstants
{
    public sealed record BusinessTypeRate(BusinessType Type, string Name, decimal RatePerThousand);

    public static IReadOnlyList<BusinessTypeRate> BusinessTypes { get; } =
    [
        new(BusinessType.Office, "Office", 1.20m),
        new(BusinessType.RetailShop, "Retail shop", 2.10m),
        new(BusinessType.Restaurant, "Restaurant", 3.40m),
        new(BusinessType.Workshop, "Workshop", 4.50m),
    ];

    public static BusinessTypeRate RateFor(BusinessType type) => BusinessTypes.Single(b => b.Type == type);

    public const decimal InsuredValueMin = 10_000.00m;
    public const decimal InsuredValueMax = 2_000_000.00m;
    public const decimal LargeValueThreshold = 500_000.00m;
    public const decimal LargeValueLoadingPercent = 10m;
    public const decimal MinimumPremium = 150.00m;
    public const int QuoteValidityDays = 30;
    public const int MaxStartDateDaysAhead = 60;
}
