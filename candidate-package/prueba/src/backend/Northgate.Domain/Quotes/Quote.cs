using Northgate.Domain.Policies;
using Northgate.Domain.Rating;

namespace Northgate.Domain.Quotes;

public enum QuoteStatus { Open, PendingReview, Rejected, Expired, Issued }

public enum ReviewOutcome { Approved, Rejected }

public sealed record ReviewDecision(ReviewOutcome Outcome, string DecidedBy, DateTime DecidedAt, string Reason);

/// <summary>Quote aggregate: priced at creation, status derived from dates and review, decided by a second agent (R01, R02, R07).</summary>
public sealed class Quote
{
    private Quote() { }

    public int Id { get; private set; }
    public string QuoteNumber { get; private set; } = null!;
    public string BusinessName { get; private set; } = null!;
    public BusinessType BusinessType { get; private set; }
    public decimal InsuredValue { get; private set; }
    public DateOnly StartDate { get; private set; }
    public decimal AnnualPremium { get; private set; }
    public DateOnly CreatedOn { get; private set; }
    public DateOnly ValidUntil => CreatedOn.AddDays(RatingConstants.QuoteValidityDays);
    public DateTime CreatedAt { get; private set; }
    public string CreatedBy { get; private set; } = null!;
    public bool ReviewRequired { get; private set; }
    public IReadOnlyList<ReviewReason> ReviewReasons { get; private set; } = [];
    public ReviewDecision? ReviewDecision { get; private set; }

    /// <summary>Concurrency token: incremented by every change (design D6).</summary>
    public int Version { get; private set; }

    /// <summary>The policy issued from this quote (loaded by EF, or linked when issuing). Issued is derived from it, never stored on the quote.</summary>
    public Policy? Policy { get; private set; }

    private string? _issuedPolicyNumber;

    public string? PolicyNumber => Policy?.PolicyNumber ?? _issuedPolicyNumber;

    public static Quote Create(string quoteNumber, string businessName, BusinessType businessType, decimal insuredValue,
        DateOnly startDate, DateOnly today, DateTime createdAt, string agent, QuoteReviewOptions options)
    {
        var reasons = QuoteReviewPolicy.Evaluate(businessType, insuredValue, options);
        return new Quote
        {
            QuoteNumber = quoteNumber,
            BusinessName = businessName,
            BusinessType = businessType,
            InsuredValue = insuredValue,
            StartDate = startDate,
            AnnualPremium = PremiumCalculator.AnnualPremium(businessType, insuredValue),
            CreatedOn = today,
            CreatedAt = createdAt,
            CreatedBy = agent,
            ReviewRequired = reasons.Count > 0,
            ReviewReasons = reasons,
        };
    }

    /// <summary>Precedence: Issued, Rejected, Expired, PendingReview, Open.</summary>
    public QuoteStatus StatusOn(DateOnly today)
    {
        if (PolicyNumber is not null) return QuoteStatus.Issued;
        if (ReviewDecision?.Outcome == ReviewOutcome.Rejected) return QuoteStatus.Rejected;
        if (today > ValidUntil) return QuoteStatus.Expired;
        if (ReviewRequired && ReviewDecision is null) return QuoteStatus.PendingReview;
        return QuoteStatus.Open;
    }

    public void Approve(string agent, string reason, DateOnly today, DateTime decidedAt) =>
        Decide(ReviewOutcome.Approved, agent, reason, today, decidedAt);

    public void Reject(string agent, string reason, DateOnly today, DateTime decidedAt) =>
        Decide(ReviewOutcome.Rejected, agent, reason, today, decidedAt);

    internal void MarkIssued(string policyNumber)
    {
        _issuedPolicyNumber = policyNumber;
        Version++;
    }

    internal void LinkPolicy(Policy policy) => Policy = policy;

    internal BusinessRuleException ExpiredError() =>
        new("QUOTE_EXPIRED", $"Quote {QuoteNumber} expired on {ValidUntil:yyyy-MM-dd}. Create a new quote.");

    private void Decide(ReviewOutcome outcome, string agent, string reason, DateOnly today, DateTime decidedAt)
    {
        var status = StatusOn(today);
        if (status == QuoteStatus.Expired)
            throw ExpiredError();
        if (status != QuoteStatus.PendingReview)
            throw new BusinessRuleException("QUOTE_NOT_PENDING_REVIEW", $"Quote {QuoteNumber} is not pending review.");
        if (string.Equals(agent.Trim(), CreatedBy.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("SELF_APPROVAL_NOT_ALLOWED", "The agent who created a quote cannot decide its review.");

        ReviewDecision = new ReviewDecision(outcome, agent, decidedAt, reason);
        Version++;
    }
}
