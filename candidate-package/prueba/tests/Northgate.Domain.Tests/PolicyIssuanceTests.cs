using Northgate.Domain;
using Northgate.Domain.Policies;
using Northgate.Domain.Quotes;
using Northgate.Domain.Rating;

namespace Northgate.Domain.Tests;

// Proposed Policy aggregate API (namespace Northgate.Domain.Policies; D12 asks test-writer to propose it):
//
//   enum PolicyStatus { Active, Cancelled, Expired }
//   enum MovementType { Issue, Endorsement, Cancellation }
//   sealed record PolicyVersion(int VersionNumber, DateOnly EffectiveDate, decimal InsuredValue, decimal AnnualPremium,
//                               DateTime RecordedAt, string RecordedBy)
//   sealed record PremiumMovement(MovementType Type, int VersionNumber, DateOnly EffectiveDate, decimal Amount,
//                                 DateTime RecordedAt, string RecordedBy, string Reason)
//
//   static Policy Policy.Issue(Quote quote, string policyNumber, DateOnly today, DateTime recordedAt, string agent)
//       - checks the quote by its status on `today` (precedence: Issued, Rejected, Expired, PendingReview, Open) and throws
//         BusinessRuleException: Issued -> QUOTE_ALREADY_ISSUED, Rejected/PendingReview -> QUOTE_REVIEW_REQUIRED,
//         Expired -> QUOTE_EXPIRED (detail states the ValidUntil date), Open with StartDate < today -> QUOTE_START_DATE_PASSED.
//       - on success: copies business, insured value and annual premium from the quote; Term = PolicyTerm.FromStart(quote.StartDate);
//         version 1 effective on the start date; one Issue movement (+annual premium, effective on the start date, version 1,
//         reason "Issued from quote <number>"); calls quote.MarkIssued(policyNumber). On failure the quote is left unchanged.
//   PolicyStatus policy.StatusOn(DateOnly today)
//   Properties: Id, PolicyNumber, QuoteNumber, BusinessName, BusinessType, Term (PolicyTerm), IsCancelled,
//               CancellationEffectiveDate, IssuedAt, IssuedBy, Version, Versions, Movements
//   (Endorse / Cancel are proposed with group 7.)

/// <summary>specs/policy-issuance: domain rules of issuing a policy from a quote.</summary>
public class PolicyIssuanceTests
{
    private static readonly DateTime RecordedAt = new(2026, 12, 10, 9, 30, 0, DateTimeKind.Utc);

    private static QuoteReviewOptions Options() => new()
    {
        GeneralThreshold = 1_000_000.00m,
        HazardousTrades = ["Restaurant", "Workshop"],
        HazardousThreshold = 750_000.00m,
    };

    private static Quote NewQuote(DateOnly created, DateOnly start, BusinessType type = BusinessType.RetailShop,
        decimal insuredValue = 200_000.00m, string agent = "ana") =>
        Quote.Create("Q-2026-000001", "Blue Fern Café", type, insuredValue, start, created,
            created.ToDateTime(new TimeOnly(10, 0), DateTimeKind.Utc), agent, Options());

    private static Policy Issue(Quote quote, DateOnly today, string agent = "luis") =>
        Policy.Issue(quote, "NGC-2026-000001", today, RecordedAt, agent);

    private static BusinessRuleException IssueFails(Quote quote, DateOnly today) =>
        Assert.Throws<BusinessRuleException>(() => Issue(quote, today));

    [Fact]
    public void Policy_issued()
    {
        var quote = NewQuote(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 15));

        var policy = Issue(quote, new DateOnly(2026, 12, 10));

        Assert.Equal("NGC-2026-000001", policy.PolicyNumber);
        Assert.Equal("Q-2026-000001", policy.QuoteNumber);
        Assert.Equal("Blue Fern Café", policy.BusinessName);
        Assert.Equal(BusinessType.RetailShop, policy.BusinessType);
        Assert.Equal(PolicyStatus.Active, policy.StatusOn(new DateOnly(2026, 12, 10)));
        Assert.Equal(new DateOnly(2026, 12, 15), policy.Term.Start);
        Assert.Equal(new DateOnly(2027, 12, 14), policy.Term.End);
        Assert.Equal("luis", policy.IssuedBy);

        var version = Assert.Single(policy.Versions);
        Assert.Equal(1, version.VersionNumber);
        Assert.Equal(new DateOnly(2026, 12, 15), version.EffectiveDate);
        Assert.Equal(200_000.00m, version.InsuredValue);
        Assert.Equal(420.00m, version.AnnualPremium);

        var movement = Assert.Single(policy.Movements);
        Assert.Equal(MovementType.Issue, movement.Type);
        Assert.Equal(1, movement.VersionNumber);
        Assert.Equal(new DateOnly(2026, 12, 15), movement.EffectiveDate);
        Assert.Equal(420.00m, movement.Amount);
        Assert.Equal("luis", movement.RecordedBy);
        Assert.Equal("Issued from quote Q-2026-000001", movement.Reason);
        Assert.Equal(RecordedAt, movement.RecordedAt);

        Assert.Equal(QuoteStatus.Issued, quote.StatusOn(new DateOnly(2026, 12, 10)));
        Assert.Equal("NGC-2026-000001", quote.PolicyNumber);
    }

    [Fact]
    public void Issue_on_the_last_valid_day()
    {
        var quote = NewQuote(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));

        var policy = Issue(quote, new DateOnly(2026, 12, 31));

        Assert.Equal("NGC-2026-000001", policy.PolicyNumber);
    }

    [Fact]
    public void Issue_one_day_after_validity()
    {
        var quote = NewQuote(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15));

        var ex = IssueFails(quote, new DateOnly(2027, 1, 1));

        Assert.Equal("QUOTE_EXPIRED", ex.Code);
        Assert.Null(quote.PolicyNumber);
    }

    [Fact]
    public void Expired_error_detail_states_the_date_the_quote_expired()
    {
        var quote = NewQuote(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15));

        var ex = IssueFails(quote, new DateOnly(2027, 1, 1));

        Assert.Contains("2026-12-31", ex.Detail); // ValidUntil; see ambiguity note in the task report
    }

    [Fact]
    public void Second_issue()
    {
        var quote = NewQuote(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15));
        Issue(quote, new DateOnly(2026, 12, 2));

        var ex = IssueFails(quote, new DateOnly(2026, 12, 3));

        Assert.Equal("QUOTE_ALREADY_ISSUED", ex.Code);
    }

    [Fact]
    public void Pending_review()
    {
        var quote = NewQuote(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15), BusinessType.Office, 1_500_000.00m);

        var ex = IssueFails(quote, new DateOnly(2026, 12, 2));

        Assert.Equal("QUOTE_REVIEW_REQUIRED", ex.Code);
        Assert.Null(quote.PolicyNumber);
    }

    [Fact]
    public void Rejected()
    {
        var quote = NewQuote(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15), BusinessType.Office, 1_500_000.00m);
        quote.Reject("luis", "No fire inspection certificate", new DateOnly(2026, 12, 1), RecordedAt);

        var ex = IssueFails(quote, new DateOnly(2026, 12, 2));

        Assert.Equal("QUOTE_REVIEW_REQUIRED", ex.Code);
    }

    [Fact]
    public void Approved()
    {
        var quote = NewQuote(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15), BusinessType.Office, 1_500_000.00m);
        quote.Approve("luis", "Sprinklers verified on site", new DateOnly(2026, 12, 1), RecordedAt);

        var policy = Issue(quote, new DateOnly(2026, 12, 2));

        Assert.Equal("NGC-2026-000001", policy.PolicyNumber);
        Assert.Equal(QuoteStatus.Issued, quote.StatusOn(new DateOnly(2026, 12, 2)));
    }

    [Fact]
    public void Start_date_passed()
    {
        var quote = NewQuote(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1));

        var ex = IssueFails(quote, new DateOnly(2026, 12, 2));

        Assert.Equal("QUOTE_START_DATE_PASSED", ex.Code);
        Assert.Null(quote.PolicyNumber);
    }

    [Fact]
    public void Start_date_is_today()
    {
        var quote = NewQuote(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 5));

        var policy = Issue(quote, new DateOnly(2026, 12, 5));

        Assert.Equal(new DateOnly(2026, 12, 5), policy.Term.Start);
    }

    [Fact]
    public void Rejected_and_expired()
    {
        var quote = NewQuote(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15), BusinessType.Office, 1_500_000.00m);
        quote.Reject("luis", "No fire inspection certificate", new DateOnly(2026, 12, 1), RecordedAt);

        var ex = IssueFails(quote, new DateOnly(2027, 1, 5));

        Assert.Equal("QUOTE_REVIEW_REQUIRED", ex.Code);
    }

    [Fact]
    public void Pending_review_and_expired()
    {
        var quote = NewQuote(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15), BusinessType.Office, 1_500_000.00m);

        var ex = IssueFails(quote, new DateOnly(2027, 1, 5));

        Assert.Equal("QUOTE_EXPIRED", ex.Code);
    }
}
