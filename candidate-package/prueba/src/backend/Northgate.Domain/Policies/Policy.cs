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

    /// <summary>Creates the next version and an Endorsement movement (R03). Rules in order: active, range, sequence, no change; on failure nothing changes.</summary>
    public void Endorse(decimal newInsuredValue, DateOnly effectiveDate, string reason, DateOnly today, DateTime recordedAt, string agent)
    {
        var latest = CheckChangeAllowed(effectiveDate, today);
        if (newInsuredValue == latest.InsuredValue)
            throw new BusinessRuleException("NO_CHANGE", "The new insured value is the same as the current insured value.");

        var newPremium = PremiumCalculator.AnnualPremium(BusinessType, newInsuredValue);
        var amount = ProRata.Amount(newPremium - latest.AnnualPremium, Term.DaysRemaining(effectiveDate), Term.Days);
        var number = latest.VersionNumber + 1;
        _versions.Add(new PolicyVersion(number, effectiveDate, newInsuredValue, newPremium, recordedAt, agent));
        _movements.Add(new PremiumMovement(MovementType.Endorsement, number, effectiveDate, amount, recordedAt, agent, reason));
        Version++;
    }

    /// <summary>Records a Cancellation movement on the version in force and cancels the policy (R04). Rules in order: active, range, sequence.</summary>
    public void Cancel(DateOnly effectiveDate, string reason, DateOnly today, DateTime recordedAt, string agent)
    {
        var latest = CheckChangeAllowed(effectiveDate, today);
        var amount = -ProRata.Amount(latest.AnnualPremium, Term.DaysRemaining(effectiveDate), Term.Days);
        _movements.Add(new PremiumMovement(MovementType.Cancellation, latest.VersionNumber, effectiveDate, amount, recordedAt, agent, reason));
        IsCancelled = true;
        CancellationEffectiveDate = effectiveDate;
        Version++;
    }

    private PolicyVersion CheckChangeAllowed(DateOnly effectiveDate, DateOnly today)
    {
        if (StatusOn(today) != PolicyStatus.Active)
            throw new BusinessRuleException("POLICY_NOT_ACTIVE", $"Policy {PolicyNumber} is not active.");
        if (effectiveDate < today || !Term.Contains(effectiveDate))
            throw new BusinessRuleException("EFFECTIVE_DATE_OUT_OF_RANGE",
                $"The effective date must be today or later and within the term {Term.Start:yyyy-MM-dd} to {Term.End:yyyy-MM-dd}.");
        var latest = _versions.MaxBy(v => v.VersionNumber)!;
        if (effectiveDate < latest.EffectiveDate)
            throw new BusinessRuleException("EFFECTIVE_DATE_OUT_OF_SEQUENCE",
                $"The effective date cannot be earlier than the latest version ({latest.EffectiveDate:yyyy-MM-dd}).");
        return latest;
    }

    public PolicyStatus StatusOn(DateOnly today)
    {
        if (IsCancelled) return PolicyStatus.Cancelled;
        return today > Term.End ? PolicyStatus.Expired : PolicyStatus.Active;
    }
}
