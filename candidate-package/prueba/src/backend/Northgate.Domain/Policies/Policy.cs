using Northgate.Domain.Quotes;
using Northgate.Domain.Rating;

namespace Northgate.Domain.Policies;

public enum PolicyStatus { Active, Cancelled, Expired }

public enum MovementType { Issue, Endorsement, Cancellation }

/// <summary>A version of the policy. <see cref="Id"/> is assigned by the database.</summary>
public sealed record PolicyVersion(int VersionNumber, DateOnly EffectiveDate, decimal InsuredValue, decimal AnnualPremium, DateTime RecordedAt, string RecordedBy)
{
    public int Id { get; private set; }
}

/// <summary>An append-only premium movement (NFR1). <see cref="Id"/> is assigned by the database.</summary>
public sealed record PremiumMovement(MovementType Type, int VersionNumber, DateOnly EffectiveDate, decimal Amount, DateTime RecordedAt, string RecordedBy, string Reason)
{
    public int Id { get; private set; }
}

/// <summary>Policy aggregate: issued once from a valid quote, versioned, with an append-only premium ledger (R02, NFR1).</summary>
public sealed class Policy
{
    private readonly List<PolicyVersion> _versions = [];
    private readonly List<PremiumMovement> _movements = [];

    private Policy() { }

    public int Id { get; private set; }
    public string PolicyNumber { get; private set; } = null!;

    /// <summary>Foreign key to the quote; unique, so a quote becomes at most one policy (A21).</summary>
    public int QuoteId { get; private set; }

    public Quote Quote { get; private set; } = null!;
    public string QuoteNumber => Quote.QuoteNumber;
    public string BusinessName { get; private set; } = null!;

    /// <summary>Upper-case invariant copy of the trimmed business name, for case-insensitive search (design D6).</summary>
    public string BusinessNameSearch { get; private set; } = null!;

    public BusinessType BusinessType { get; private set; }
    public PolicyTerm Term { get; private set; }
    public bool IsCancelled { get; private set; }
    public DateOnly? CancellationEffectiveDate { get; private set; }
    public DateTime IssuedAt { get; private set; }
    public string IssuedBy { get; private set; } = null!;

    /// <summary>Concurrency token: incremented by every change (design D6).</summary>
    public int Version { get; private set; }

    public IReadOnlyList<PolicyVersion> Versions => _versions;
    public IReadOnlyList<PremiumMovement> Movements => _movements;

    /// <summary>Checks the quote by its status on <paramref name="today"/> and issues the policy; on failure the quote is unchanged.</summary>
    public static Policy Issue(Quote quote, string policyNumber, DateOnly today, DateTime recordedAt, string agent)
    {
        switch (quote.StatusOn(today))
        {
            case QuoteStatus.Issued:
                throw new BusinessRuleException("QUOTE_ALREADY_ISSUED", $"Quote {quote.QuoteNumber} was already issued as policy {quote.PolicyNumber}.");
            case QuoteStatus.Rejected:
            case QuoteStatus.PendingReview:
                throw new BusinessRuleException("QUOTE_REVIEW_REQUIRED", $"Quote {quote.QuoteNumber} must be approved in review before it can be issued.");
            case QuoteStatus.Expired:
                throw quote.ExpiredError();
        }
        if (quote.StartDate < today)
            throw new BusinessRuleException("QUOTE_START_DATE_PASSED",
                $"Quote {quote.QuoteNumber} has a start date in the past ({quote.StartDate:yyyy-MM-dd}). Create a new quote.");

        var policy = new Policy
        {
            PolicyNumber = policyNumber,
            QuoteId = quote.Id,
            Quote = quote,
            BusinessName = quote.BusinessName,
            BusinessNameSearch = quote.BusinessName.Trim().ToUpperInvariant(),
            BusinessType = quote.BusinessType,
            Term = PolicyTerm.FromStart(quote.StartDate),
            IssuedAt = recordedAt,
            IssuedBy = agent,
            Version = 1,
        };
        policy._versions.Add(new PolicyVersion(1, quote.StartDate, quote.InsuredValue, quote.AnnualPremium, recordedAt, agent));
        policy._movements.Add(new PremiumMovement(MovementType.Issue, 1, quote.StartDate, quote.AnnualPremium, recordedAt, agent,
            $"Issued from quote {quote.QuoteNumber}"));
        quote.MarkIssued(policyNumber);
        quote.LinkPolicy(policy);
        return policy;
    }

    public PolicyStatus StatusOn(DateOnly today)
    {
        if (IsCancelled) return PolicyStatus.Cancelled;
        return today > Term.End ? PolicyStatus.Expired : PolicyStatus.Active;
    }
}
