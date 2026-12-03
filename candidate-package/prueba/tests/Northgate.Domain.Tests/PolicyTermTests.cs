using Northgate.Domain.Rating;

namespace Northgate.Domain.Tests;

/// <summary>premium-rating spec: policy term dates and days remaining.</summary>
public class PolicyTermTests
{
    // Requirement: Policy term dates
    [Fact]
    public void Regular_term()
    {
        var term = PolicyTerm.FromStart(new DateOnly(2026, 12, 15));
        Assert.Equal(new DateOnly(2027, 12, 14), term.End);
        Assert.Equal(365, term.Days);
    }

    [Fact]
    public void Term_containing_29_February()
    {
        var term = PolicyTerm.FromStart(new DateOnly(2027, 3, 1));
        Assert.Equal(new DateOnly(2028, 2, 29), term.End);
        Assert.Equal(366, term.Days);
    }

    [Fact]
    public void Term_starting_on_29_February()
    {
        var term = PolicyTerm.FromStart(new DateOnly(2028, 2, 29));
        Assert.Equal(new DateOnly(2029, 2, 28), term.End);
        Assert.Equal(366, term.Days);
    }

    // Requirement: Days remaining in the term
    private static readonly PolicyTerm Term = new(new DateOnly(2026, 12, 15), new DateOnly(2027, 12, 14));

    [Fact]
    public void Mid_term_effective_date() =>
        Assert.Equal(183, Term.DaysRemaining(new DateOnly(2027, 6, 15)));

    [Fact]
    public void Effective_on_the_start_date() =>
        Assert.Equal(365, Term.DaysRemaining(new DateOnly(2026, 12, 15)));

    [Fact]
    public void Effective_on_the_end_date() =>
        Assert.Equal(1, Term.DaysRemaining(new DateOnly(2027, 12, 14)));
}
