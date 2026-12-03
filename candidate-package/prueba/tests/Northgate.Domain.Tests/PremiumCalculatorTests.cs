using Northgate.Domain.Rating;

namespace Northgate.Domain.Tests;

/// <summary>premium-rating spec: base premium, large-value loading, minimum premium, rounding of premiums.</summary>
public class PremiumCalculatorTests
{
    // Requirement: Base annual premium by business type
    [Fact]
    public void Retail_shop_base_premium() =>
        Assert.Equal(420.00m, PremiumCalculator.AnnualPremium(BusinessType.RetailShop, 200_000.00m));

    [Fact]
    public void Restaurant_base_premium() =>
        Assert.Equal(850.00m, PremiumCalculator.AnnualPremium(BusinessType.Restaurant, 250_000.00m));

    [Fact]
    public void Workshop_base_premium() =>
        Assert.Equal(1_350.00m, PremiumCalculator.AnnualPremium(BusinessType.Workshop, 300_000.00m));

    [Fact]
    public void Office_base_premium() =>
        Assert.Equal(480.00m, PremiumCalculator.AnnualPremium(BusinessType.Office, 400_000.00m));

    // Requirement: Large-value loading
    [Fact]
    public void Exactly_500000_has_no_loading() =>
        Assert.Equal(1_700.00m, PremiumCalculator.AnnualPremium(BusinessType.Restaurant, 500_000.00m));

    [Fact]
    public void One_cent_above_500000_has_the_loading() =>
        Assert.Equal(1_870.00m, PremiumCalculator.AnnualPremium(BusinessType.Restaurant, 500_000.01m));

    [Fact]
    public void Maximum_insured_value_with_loading() =>
        Assert.Equal(9_900.00m, PremiumCalculator.AnnualPremium(BusinessType.Workshop, 2_000_000.00m));

    // Requirement: Minimum annual premium
    [Fact]
    public void Small_insured_value_is_raised_to_the_minimum() =>
        Assert.Equal(150.00m, PremiumCalculator.AnnualPremium(BusinessType.Office, 10_000.00m));

    [Fact]
    public void Premium_exactly_at_the_minimum() =>
        Assert.Equal(150.00m, PremiumCalculator.AnnualPremium(BusinessType.Office, 125_000.00m));

    [Fact]
    public void Premium_just_above_the_minimum() =>
        Assert.Equal(150.01m, PremiumCalculator.AnnualPremium(BusinessType.Office, 125_010.00m));

    // Requirement: Rounding of amounts
    [Fact]
    public void Midpoint_rounds_away_from_zero() =>
        Assert.Equal(210.11m, PremiumCalculator.AnnualPremium(BusinessType.RetailShop, 100_050.00m));

    [Fact]
    public void No_intermediate_rounding_before_the_loading() =>
        Assert.Equal(2_475.05m, PremiumCalculator.AnnualPremium(BusinessType.Workshop, 500_010.00m));

    [Fact]
    public void Negative_midpoint_rounds_away_from_zero_Money_Round() =>
        Assert.Equal(-0.13m, Money.Round(-0.125m));

    // Same scenario through ProRata: -1.00 x 1 / 8 = -0.125 before rounding.
    [Fact]
    public void Negative_midpoint_rounds_away_from_zero_ProRata() =>
        Assert.Equal(-0.13m, ProRata.Amount(-1.00m, 1, 8));
}
