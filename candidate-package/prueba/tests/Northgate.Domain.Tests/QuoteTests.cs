using Northgate.Domain;
using Northgate.Domain.Quotes;
using Northgate.Domain.Rating;

namespace Northgate.Domain.Tests;

// Proposed Quote aggregate API (namespace Northgate.Domain.Quotes; D12 asks test-writer to propose it):
//
//   enum QuoteStatus { Open, PendingReview, Rejected, Expired, Issued }
//   enum ReviewOutcome { Approved, Rejected }
//   sealed record ReviewDecision(ReviewOutcome Outcome, string DecidedBy, DateTime DecidedAt, string Reason)
//   sealed class QuoteReviewOptions { decimal GeneralThreshold; string[] HazardousTrades; decimal HazardousThreshold }
//
//   static Quote Quote.Create(string quoteNumber, string businessName, BusinessType businessType, decimal insuredValue,
//                             DateOnly startDate, DateOnly today, DateTime createdAt, string agent, QuoteReviewOptions options)
//       - input is already validated (FluentValidation in the API); trims nothing, computes AnnualPremium with
//         PremiumCalculator, CreatedOn = today, ValidUntil = today + 30 days, evaluates and stores review reasons
//         (messages rendered with the thresholds in force), ReviewRequired = reasons.Count > 0.
//   QuoteStatus  quote.StatusOn(DateOnly today)    // precedence: Issued, Rejected, Expired, PendingReview, Open
//   void quote.Approve(string agent, string reason, DateOnly today, DateTime decidedAt)
//   void quote.Reject (string agent, string reason, DateOnly today, DateTime decidedAt)
//       - throw BusinessRuleException: QUOTE_EXPIRED (status Expired), QUOTE_NOT_PENDING_REVIEW (any other status
//         that is not PendingReview), SELF_APPROVAL_NOT_ALLOWED (agent == CreatedBy, quote PendingReview)
//   void quote.MarkIssued(string policyNumber)     // sets PolicyNumber; status becomes Issued
//   Properties: QuoteNumber, BusinessName, BusinessType, InsuredValue, StartDate, AnnualPremium, CreatedOn, ValidUntil,
//               CreatedAt, CreatedBy, ReviewRequired, ReviewReasons (IReadOnlyList<ReviewReason>),
//               ReviewDecision (ReviewDecision?), PolicyNumber (string?)

/// <summary>specs/quote-management and quote-review: domain rules of the Quote aggregate.</summary>
public class QuoteTests
{
    private static readonly DateOnly Dec1 = new(2026, 12, 1);
    private static readonly DateTime CreatedAt = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);

    private static QuoteReviewOptions DefaultOptions() => new()
    {
        GeneralThreshold = 1_000_000.00m,
        HazardousTrades = ["Restaurant", "Workshop"],
        HazardousThreshold = 750_000.00m,
    };

    private static Quote NewQuote(BusinessType type = BusinessType.RetailShop, decimal value = 200_000.00m,
        string agent = "ana", DateOnly? created = null, string number = "Q-2026-000005") =>
        Quote.Create(number, "Blue Fern Café", type, value, (created ?? Dec1).AddDays(14), created ?? Dec1,
            CreatedAt, agent, DefaultOptions());

    private static Quote PendingQuote() => NewQuote(BusinessType.Office, 1_500_000.00m);

    private static void AssertRule(string code, Action action) =>
        Assert.Equal(code, Assert.Throws<BusinessRuleException>(action).Code);

    // ---- quote-management ----

    [Fact]
    public void Quote_created_and_priced_sets_premium_validity_status_and_agent()
    {
        var quote = Quote.Create("Q-2026-000001", "Blue Fern Café", BusinessType.RetailShop, 200_000.00m,
            new DateOnly(2026, 12, 15), Dec1, CreatedAt, "ana", DefaultOptions());

        Assert.Equal("Q-2026-000001", quote.QuoteNumber);
        Assert.Equal(420.00m, quote.AnnualPremium);
        Assert.Equal(Dec1, quote.CreatedOn);
        Assert.Equal(new DateOnly(2026, 12, 31), quote.ValidUntil);
        Assert.Equal(QuoteStatus.Open, quote.StatusOn(Dec1));
        Assert.Equal("ana", quote.CreatedBy);
        Assert.False(quote.ReviewRequired);
    }

    [Fact]
    public void Last_valid_day_is_Open()
    {
        var quote = NewQuote();
        Assert.Equal(QuoteStatus.Open, quote.StatusOn(new DateOnly(2026, 12, 31)));
    }

    [Fact]
    public void First_expired_day_is_Expired()
    {
        var quote = NewQuote();
        Assert.Equal(QuoteStatus.Expired, quote.StatusOn(new DateOnly(2027, 1, 1)));
    }

    [Fact]
    public void Pending_review_quote_that_expires_is_Expired()
    {
        var quote = PendingQuote();
        Assert.Equal(QuoteStatus.PendingReview, quote.StatusOn(Dec1));
        Assert.Equal(QuoteStatus.Expired, quote.StatusOn(new DateOnly(2027, 1, 1)));
    }

    [Fact]
    public void Issued_quote_is_never_shown_as_expired()
    {
        var quote = NewQuote();
        quote.MarkIssued("NGC-2026-000001");

        Assert.Equal(QuoteStatus.Issued, quote.StatusOn(new DateOnly(2027, 1, 15)));
        Assert.Equal("NGC-2026-000001", quote.PolicyNumber);
    }

    // ---- quote-review: rule evaluation ----

    [Fact]
    public void At_the_general_threshold_no_review()
    {
        var quote = NewQuote(BusinessType.Office, 1_000_000.00m);
        Assert.Equal(QuoteStatus.Open, quote.StatusOn(Dec1));
        Assert.Empty(quote.ReviewReasons);
        Assert.Empty(QuoteReviewPolicy.Evaluate(BusinessType.Office, 1_000_000.00m, DefaultOptions()));
    }

    [Fact]
    public void Above_the_general_threshold_requires_review_HIGH_INSURED_VALUE()
    {
        var quote = NewQuote(BusinessType.Office, 1_000_000.01m);
        Assert.Equal(QuoteStatus.PendingReview, quote.StatusOn(Dec1));
        Assert.Equal(["HIGH_INSURED_VALUE"], quote.ReviewReasons.Select(r => r.Code));
        Assert.Equal(1_320.00m, quote.AnnualPremium);
        Assert.True(quote.ReviewRequired);
    }

    [Fact]
    public void Hazardous_trade_at_its_threshold_no_review()
    {
        var quote = NewQuote(BusinessType.Restaurant, 750_000.00m);
        Assert.Equal(QuoteStatus.Open, quote.StatusOn(Dec1));
        Assert.Empty(quote.ReviewReasons);
    }

    [Fact]
    public void Hazardous_trade_above_its_threshold_requires_review_HIGH_HAZARD_TRADE()
    {
        var quote = NewQuote(BusinessType.Restaurant, 750_000.01m);
        Assert.Equal(QuoteStatus.PendingReview, quote.StatusOn(Dec1));
        Assert.Equal(["HIGH_HAZARD_TRADE"], quote.ReviewReasons.Select(r => r.Code));
        Assert.Equal(2_805.00m, quote.AnnualPremium);
    }

    [Fact]
    public void Non_hazardous_trade_between_the_thresholds_no_review()
    {
        var quote = NewQuote(BusinessType.RetailShop, 900_000.00m);
        Assert.Equal(QuoteStatus.Open, quote.StatusOn(Dec1));
        Assert.Empty(quote.ReviewReasons);
    }

    [Fact]
    public void Both_reasons_for_a_workshop_of_1_500_000()
    {
        var quote = NewQuote(BusinessType.Workshop, 1_500_000.00m);
        Assert.Equal(QuoteStatus.PendingReview, quote.StatusOn(Dec1));
        Assert.Equal(["HIGH_INSURED_VALUE", "HIGH_HAZARD_TRADE"], quote.ReviewReasons.Select(r => r.Code));
        Assert.Equal(7_425.00m, quote.AnnualPremium);
    }

    // ---- quote-review: messages ----

    [Fact]
    public void General_threshold_message()
    {
        var reason = Assert.Single(QuoteReviewPolicy.Evaluate(BusinessType.Office, 1_000_000.01m, DefaultOptions()));
        Assert.Equal("HIGH_INSURED_VALUE", reason.Code);
        Assert.Equal("Insured values above 1,000,000.00 require review.", reason.Message);
    }

    [Fact]
    public void Hazardous_trade_message()
    {
        var reason = Assert.Single(QuoteReviewPolicy.Evaluate(BusinessType.Restaurant, 750_000.01m, DefaultOptions()));
        Assert.Equal("HIGH_HAZARD_TRADE", reason.Code);
        Assert.Equal("Restaurant quotes above 750,000.00 require review (hazardous trade).", reason.Message);
    }

    [Fact]
    public void Message_keeps_the_threshold_applied_at_creation()
    {
        var quote = NewQuote(BusinessType.Office, 1_000_000.01m);

        // The quote holds its reasons; a different rule evaluated later does not change them.
        var changed = DefaultOptions();
        changed.GeneralThreshold = 800_000.00m;
        _ = QuoteReviewPolicy.Evaluate(BusinessType.Office, 1_000_000.01m, changed);

        Assert.Equal("Insured values above 1,000,000.00 require review.", Assert.Single(quote.ReviewReasons).Message);
    }

    // ---- quote-review: configurable rule ----

    [Fact]
    public void Lower_general_threshold_applies_to_new_quotes()
    {
        var options = DefaultOptions();
        options.GeneralThreshold = 800_000.00m;

        var quote = Quote.Create("Q-2026-000006", "Blue Fern Café", BusinessType.Office, 900_000.00m,
            Dec1.AddDays(14), Dec1, CreatedAt, "ana", options);

        Assert.Equal(QuoteStatus.PendingReview, quote.StatusOn(Dec1));
        Assert.Equal("HIGH_INSURED_VALUE", Assert.Single(quote.ReviewReasons).Code);
    }

    [Fact]
    public void Existing_quotes_are_not_re_evaluated()
    {
        var quote = NewQuote(BusinessType.Office, 900_000.00m);

        var lowered = DefaultOptions();
        lowered.GeneralThreshold = 800_000.00m;
        _ = QuoteReviewPolicy.Evaluate(BusinessType.Office, 900_000.00m, lowered);

        Assert.Equal(QuoteStatus.Open, quote.StatusOn(Dec1));
    }

    // ---- quote-review: decisions ----

    [Fact]
    public void Approval_by_a_second_agent_makes_the_quote_Open_and_records_the_decision()
    {
        var quote = PendingQuote();
        var decidedAt = new DateTime(2026, 12, 2, 9, 30, 0, DateTimeKind.Utc);

        quote.Approve("luis", "Sprinklers verified on site", new DateOnly(2026, 12, 2), decidedAt);

        Assert.Equal(QuoteStatus.Open, quote.StatusOn(new DateOnly(2026, 12, 2)));
        var decision = quote.ReviewDecision!;
        Assert.Equal(ReviewOutcome.Approved, decision.Outcome);
        Assert.Equal("luis", decision.DecidedBy);
        Assert.Equal(decidedAt, decision.DecidedAt);
        Assert.Equal("Sprinklers verified on site", decision.Reason);
    }

    [Fact]
    public void Rejection_makes_the_quote_Rejected()
    {
        var quote = PendingQuote();

        quote.Reject("luis", "No fire inspection certificate", Dec1, CreatedAt);

        Assert.Equal(QuoteStatus.Rejected, quote.StatusOn(Dec1));
        Assert.Equal(ReviewOutcome.Rejected, quote.ReviewDecision!.Outcome);
    }

    [Fact]
    public void Approval_keeps_the_original_validity()
    {
        var quote = PendingQuote();

        quote.Approve("luis", "Sprinklers verified on site", new DateOnly(2026, 12, 20), CreatedAt);

        Assert.Equal(new DateOnly(2026, 12, 31), quote.ValidUntil);
        Assert.Equal(QuoteStatus.Open, quote.StatusOn(new DateOnly(2026, 12, 31)));
        Assert.Equal(QuoteStatus.Expired, quote.StatusOn(new DateOnly(2027, 1, 1)));
    }

    [Fact]
    public void Creator_tries_to_approve_is_SELF_APPROVAL_NOT_ALLOWED_and_quote_stays_PendingReview()
    {
        var quote = PendingQuote();

        AssertRule("SELF_APPROVAL_NOT_ALLOWED", () => quote.Approve("ana", "Looks fine to me", Dec1, CreatedAt));

        Assert.Equal(QuoteStatus.PendingReview, quote.StatusOn(Dec1));
        Assert.Null(quote.ReviewDecision);
    }

    [Fact]
    public void Quote_without_review_cannot_be_decided_QUOTE_NOT_PENDING_REVIEW()
    {
        var quote = NewQuote(BusinessType.RetailShop, 200_000.00m);

        AssertRule("QUOTE_NOT_PENDING_REVIEW", () => quote.Approve("luis", "Not needed really", Dec1, CreatedAt));
        AssertRule("QUOTE_NOT_PENDING_REVIEW", () => quote.Reject("luis", "Not needed really", Dec1, CreatedAt));
    }

    [Fact]
    public void Expired_quote_cannot_be_decided_QUOTE_EXPIRED()
    {
        var quote = NewQuote(BusinessType.RetailShop, 200_000.00m);
        var pending = PendingQuote();
        var expiredDay = new DateOnly(2027, 1, 1);

        AssertRule("QUOTE_EXPIRED", () => quote.Approve("luis", "Too late now", expiredDay, CreatedAt));
        AssertRule("QUOTE_EXPIRED", () => pending.Approve("luis", "Too late now", expiredDay, CreatedAt));
        AssertRule("QUOTE_EXPIRED", () => pending.Reject("luis", "Too late now", expiredDay, CreatedAt));
    }

    [Fact]
    public void Creator_with_a_different_case_is_SELF_APPROVAL_NOT_ALLOWED()
    {
        var quote = PendingQuote();

        AssertRule("SELF_APPROVAL_NOT_ALLOWED", () => quote.Approve(" Ana ", "Looks fine to me", Dec1, CreatedAt));
        AssertRule("SELF_APPROVAL_NOT_ALLOWED", () => quote.Reject(" Ana ", "Looks bad to me", Dec1, CreatedAt));

        Assert.Equal(QuoteStatus.PendingReview, quote.StatusOn(Dec1));
    }

    [Fact]
    public void Creator_decides_an_expired_quote_is_QUOTE_EXPIRED()
    {
        var quote = PendingQuote();
        var expiredDay = new DateOnly(2027, 1, 1);

        AssertRule("QUOTE_EXPIRED", () => quote.Approve("ana", "Too late now", expiredDay, CreatedAt));
        AssertRule("QUOTE_EXPIRED", () => quote.Reject("ana", "Too late now", expiredDay, CreatedAt));
    }
}
