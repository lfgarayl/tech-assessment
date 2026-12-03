namespace Northgate.Domain.Rating;

/// <summary>Rating constants from the statement. Constants only; the calculator lives elsewhere.</summary>
public static class RatingConstants
{
    public sealed record BusinessTypeRate(string Code, string Name, decimal RatePerThousand);

    public static IReadOnlyList<BusinessTypeRate> BusinessTypes { get; } =
    [
        new("Office", "Office", 1.20m),
        new("RetailShop", "Retail shop", 2.10m),
        new("Restaurant", "Restaurant", 3.40m),
        new("Workshop", "Workshop", 4.50m),
    ];

    public const decimal InsuredValueMin = 10_000.00m;
    public const decimal InsuredValueMax = 2_000_000.00m;
    public const decimal LargeValueThreshold = 500_000.00m;
    public const decimal LargeValueLoadingPercent = 10m;
    public const decimal MinimumPremium = 150.00m;
    public const int QuoteValidityDays = 30;
    public const int MaxStartDateDaysAhead = 60;
}
