using Northgate.Domain.Rating;

namespace Northgate.Domain.Tests;

/// <summary>premium-rating spec: pro-rata amount.</summary>
public class ProRataTests
{
    [Fact]
    public void Additional_premium() =>
        Assert.Equal(105.29m, ProRata.Amount(210.00m, 183, 365));

    [Fact]
    public void Return_premium() =>
        Assert.Equal(-105.29m, ProRata.Amount(-210.00m, 183, 365));

    [Fact]
    public void Full_term() =>
        Assert.Equal(210.00m, ProRata.Amount(210.00m, 365, 365));

    [Fact]
    public void Leap_year_term_uses_366_days() =>
        Assert.Equal(-208.85m, ProRata.Amount(-420.00m, 182, 366));
}
