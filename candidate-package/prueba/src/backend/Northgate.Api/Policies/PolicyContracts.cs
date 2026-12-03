using Northgate.Domain.Policies;

namespace Northgate.Api.Policies;

/// <summary>Body of POST /api/policies. The number is nullable so that the validator reports REQUIRED (design D3).</summary>
public sealed record IssuePolicyRequest(string? QuoteNumber);

/// <summary>Body of POST /api/policies/{n}/endorsements. Fields are nullable so that the validator reports REQUIRED (design D3).</summary>
public sealed record EndorsementRequest(decimal? NewInsuredValue, DateOnly? EffectiveDate, string? Reason);

/// <summary>Body of POST /api/policies/{n}/cancellation.</summary>
public sealed record CancellationRequest(DateOnly? EffectiveDate, string? Reason);

public sealed record PolicyVersionResponse(int VersionNumber, DateOnly EffectiveDate, decimal InsuredValue, decimal AnnualPremium,
    DateTime RecordedAt, string RecordedBy)
{
    public static PolicyVersionResponse From(PolicyVersion v) =>
        new(v.VersionNumber, v.EffectiveDate, v.InsuredValue, v.AnnualPremium, v.RecordedAt, v.RecordedBy);
}

public sealed record PremiumMovementResponse(int MovementId, MovementType Type, int VersionNumber, DateOnly EffectiveDate, decimal Amount,
    DateTime RecordedAt, string RecordedBy, string Reason)
{
    public static PremiumMovementResponse From(PremiumMovement m) =>
        new(m.Id, m.Type, m.VersionNumber, m.EffectiveDate, m.Amount, m.RecordedAt, m.RecordedBy, m.Reason);
}

public sealed record PolicyDetailResponse(
    string PolicyNumber, string BusinessName, string BusinessType, PolicyStatus Status, DateOnly TermStart, DateOnly TermEnd,
    decimal CurrentInsuredValue, decimal PremiumInForce, string QuoteNumber, int TermDays, decimal NetPremiumCharged,
    DateOnly? CancellationEffectiveDate, DateTime IssuedAt, string IssuedBy,
    IReadOnlyList<PolicyVersionResponse> Versions, IReadOnlyList<PremiumMovementResponse> Movements)
{
    public static PolicyDetailResponse From(Policy p, DateOnly today)
    {
        var latest = p.Versions.MaxBy(v => v.VersionNumber)!;
        return new(p.PolicyNumber, p.BusinessName, p.BusinessType.ToString(), p.StatusOn(today), p.Term.Start, p.Term.End,
            latest.InsuredValue, latest.AnnualPremium, p.QuoteNumber, p.Term.Days, p.Movements.Sum(m => m.Amount),
            p.CancellationEffectiveDate, p.IssuedAt, p.IssuedBy,
            p.Versions.OrderBy(v => v.VersionNumber).Select(PolicyVersionResponse.From).ToList(),
            p.Movements.OrderBy(m => m.Id).Select(PremiumMovementResponse.From).ToList());
    }
}

/// <summary>Query of GET /api/policies; page values are strings so that the validator reports INVALID_FORMAT (design D3).</summary>
public sealed record SearchPoliciesQuery(string? Query, string? Status, string? Page, string? PageSize);

public sealed record PolicySummaryResponse(string PolicyNumber, string BusinessName, string BusinessType, PolicyStatus Status, DateOnly TermStart,
    DateOnly TermEnd, decimal CurrentInsuredValue, decimal PremiumInForce);

public sealed record PolicyPageResponse(int Page, int PageSize, int TotalCount, int TotalPages, IReadOnlyList<PolicySummaryResponse> Items);
