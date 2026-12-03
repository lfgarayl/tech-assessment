using Northgate.Domain;
using Northgate.Domain.Policies;
using Northgate.Domain.Quotes;
using Northgate.Domain.Rating;

namespace Northgate.Domain.Tests;

// Proposed Policy API for task 7.1 (D12), added to the aggregate in Northgate.Domain.Policies:
//
//   void Policy.Endorse(decimal newInsuredValue, DateOnly effectiveDate, string reason, DateOnly today, DateTime recordedAt, string agent)
//       - checks, in this order, throwing BusinessRuleException:
//           POLICY_NOT_ACTIVE (StatusOn(today) is not Active), EFFECTIVE_DATE_OUT_OF_RANGE (before today, or outside Term),
//           EFFECTIVE_DATE_OUT_OF_SEQUENCE (before the latest version's effective date; same date allowed),
//           NO_CHANGE (same insured value as the latest version).
//       - on success: appends version N+1 (effective date, new insured value, PremiumCalculator.AnnualPremium(BusinessType, value)),
//         appends an Endorsement movement referencing the new version whose amount is
//         ProRata.Amount(newPremium - premiumInForce, Term.DaysRemaining(effectiveDate), Term.Days); Version++.
//       - on failure the policy is left unchanged.
//   void Policy.Cancel(DateOnly effectiveDate, string reason, DateOnly today, DateTime recordedAt, string agent)
//       - checks POLICY_NOT_ACTIVE, EFFECTIVE_DATE_OUT_OF_RANGE, EFFECTIVE_DATE_OUT_OF_SEQUENCE in this order.
//       - on success: no new version; appends a Cancellation movement referencing the latest version, amount
//         -ProRata.Amount(premiumInForce, DaysRemaining, Days); IsCancelled = true; CancellationEffectiveDate = effectiveDate; Version++.
//   Both validate nothing about reason length or agent (the API layer does).

/// <summary>specs/policy-endorsement and specs/policy-cancellation: domain rules (task 7.1).</summary>
public class PolicyChangeTests
{
    private static readonly DateOnly Today = new(2027, 6, 1);
    private static readonly DateTime RecordedAt = new(2027, 6, 1, 9, 30, 0, DateTimeKind.Utc);

    private static QuoteReviewOptions Options() => new()
    {
        GeneralThreshold = 1_000_000.00m,
        HazardousTrades = ["Restaurant", "Workshop"],
        HazardousThreshold = 750_000.00m,
    };

    /// <summary>Policy NGC-2026-000001 of the specs: RetailShop 200,000.00, term 2026-12-15 to 2027-12-14, premium 420.00.</summary>
    private static Policy NewPolicy(BusinessType type = BusinessType.RetailShop, decimal insuredValue = 200_000.00m,
        DateOnly? start = null)
    {
        var startDate = start ?? new DateOnly(2026, 12, 15);
        var created = startDate.AddDays(-5);
        var quote = Quote.Create("Q-2026-000001", "Blue Fern Café", type, insuredValue, startDate, created,
            created.ToDateTime(new TimeOnly(10, 0), DateTimeKind.Utc), "ana", Options());
        return Policy.Issue(quote, "NGC-2026-000001", created, RecordedAt, "luis");
    }

    private static void Endorse(Policy policy, decimal value, DateOnly effective, DateOnly? today = null, string agent = "ana", string reason = "New stock") =>
        policy.Endorse(value, effective, reason, today ?? Today, RecordedAt, agent);

    private static void Cancel(Policy policy, DateOnly effective, DateOnly? today = null, string agent = "ana", string reason = "Business closed") =>
        policy.Cancel(effective, reason, today ?? Today, RecordedAt, agent);

    private static BusinessRuleException Fails(Action action) => Assert.Throws<BusinessRuleException>(action);

    private static PremiumMovement LastMovement(Policy policy) => policy.Movements[^1];

    private static void AssertUnchanged(Policy policy, int versions, int movements, int version)
    {
        Assert.Equal(versions, policy.Versions.Count);
        Assert.Equal(movements, policy.Movements.Count);
        Assert.Equal(version, policy.Version);
    }

    // ---- policy-endorsement ----

    [Fact]
    public void Increase()
    {
        var policy = NewPolicy();
        var before = policy.Version;

        Endorse(policy, 300_000.00m, new DateOnly(2027, 6, 15));

        Assert.Equal(2, policy.Versions.Count);
        var version = policy.Versions[^1];
        Assert.Equal(2, version.VersionNumber);
        Assert.Equal(new DateOnly(2027, 6, 15), version.EffectiveDate);
        Assert.Equal(300_000.00m, version.InsuredValue);
        Assert.Equal(630.00m, version.AnnualPremium);
        var movement = LastMovement(policy);
        Assert.Equal(MovementType.Endorsement, movement.Type);
        Assert.Equal(2, movement.VersionNumber);
        Assert.Equal(new DateOnly(2027, 6, 15), movement.EffectiveDate);
        Assert.Equal(105.29m, movement.Amount);
        Assert.Equal("ana", movement.RecordedBy);
        Assert.Equal("New stock", movement.Reason);
        Assert.Equal(RecordedAt, movement.RecordedAt);
        Assert.Equal(2, policy.Movements.Count);
        Assert.Equal(before + 1, policy.Version);
    }

    [Fact]
    public void Decrease_gives_a_return_premium()
    {
        var policy = NewPolicy();

        Endorse(policy, 100_000.00m, new DateOnly(2027, 6, 15));

        Assert.Equal(210.00m, policy.Versions[^1].AnnualPremium);
        Assert.Equal(-105.29m, LastMovement(policy).Amount);
    }

    [Fact]
    public void Increase_crossing_the_large_value_threshold()
    {
        var policy = NewPolicy();

        Endorse(policy, 600_000.00m, new DateOnly(2027, 6, 15));

        Assert.Equal(1_386.00m, policy.Versions[^1].AnnualPremium);
        Assert.Equal(484.32m, LastMovement(policy).Amount);
    }

    [Fact]
    public void Effective_on_the_last_day_of_the_term()
    {
        var policy = NewPolicy();

        Endorse(policy, 300_000.00m, new DateOnly(2027, 12, 14));

        Assert.Equal(0.58m, LastMovement(policy).Amount);
    }

    [Fact]
    public void Effective_on_the_start_date_of_a_policy_not_yet_started()
    {
        var policy = NewPolicy();

        Endorse(policy, 300_000.00m, new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 10));

        Assert.Equal(210.00m, LastMovement(policy).Amount);
    }

    [Fact]
    public void Second_endorsement()
    {
        var policy = NewPolicy();
        Endorse(policy, 300_000.00m, new DateOnly(2027, 6, 15));

        Endorse(policy, 400_000.00m, new DateOnly(2027, 9, 14));

        Assert.Equal(3, policy.Versions.Count);
        Assert.Equal(3, policy.Versions[^1].VersionNumber);
        Assert.Equal(840.00m, policy.Versions[^1].AnnualPremium);
        Assert.Equal(52.93m, LastMovement(policy).Amount);
        Assert.Equal(3, LastMovement(policy).VersionNumber);
    }

    [Fact]
    public void Endorsement_effective_yesterday()
    {
        var policy = NewPolicy();

        var ex = Fails(() => Endorse(policy, 300_000.00m, new DateOnly(2027, 5, 31)));

        Assert.Equal("EFFECTIVE_DATE_OUT_OF_RANGE", ex.Code);
        AssertUnchanged(policy, 1, 1, policy.Version);
    }

    [Fact]
    public void Endorsement_effective_after_the_term_end()
    {
        var policy = NewPolicy();

        var ex = Fails(() => Endorse(policy, 300_000.00m, new DateOnly(2027, 12, 15)));

        Assert.Equal("EFFECTIVE_DATE_OUT_OF_RANGE", ex.Code);
    }

    [Fact]
    public void Endorsement_effective_before_the_term_start()
    {
        var policy = NewPolicy();

        var ex = Fails(() => Endorse(policy, 300_000.00m, new DateOnly(2026, 12, 12), new DateOnly(2026, 12, 10)));

        Assert.Equal("EFFECTIVE_DATE_OUT_OF_RANGE", ex.Code);
    }

    [Fact]
    public void Endorsement_earlier_than_the_latest_version()
    {
        var policy = NewPolicy();
        Endorse(policy, 300_000.00m, new DateOnly(2027, 6, 15));
        var version = policy.Version;

        var ex = Fails(() => Endorse(policy, 400_000.00m, new DateOnly(2027, 6, 10)));

        Assert.Equal("EFFECTIVE_DATE_OUT_OF_SEQUENCE", ex.Code);
        AssertUnchanged(policy, 2, 2, version);
    }

    [Fact]
    public void Endorsement_same_date_as_the_latest_version()
    {
        var policy = NewPolicy();
        Endorse(policy, 300_000.00m, new DateOnly(2027, 6, 15));

        Endorse(policy, 400_000.00m, new DateOnly(2027, 6, 15));

        Assert.Equal(3, policy.Versions.Count);
        Assert.Equal(105.29m, LastMovement(policy).Amount);
    }

    [Fact]
    public void Same_insured_value()
    {
        var policy = NewPolicy();

        var ex = Fails(() => Endorse(policy, 200_000.00m, new DateOnly(2027, 6, 15)));

        Assert.Equal("NO_CHANGE", ex.Code);
        AssertUnchanged(policy, 1, 1, policy.Version);
    }

    [Fact]
    public void Both_premiums_at_the_minimum()
    {
        var policy = NewPolicy(BusinessType.Office, 50_000.00m);
        Assert.Equal(150.00m, policy.Versions[0].AnnualPremium);

        Endorse(policy, 60_000.00m, new DateOnly(2027, 6, 15));

        Assert.Equal(2, policy.Versions.Count);
        Assert.Equal(150.00m, policy.Versions[^1].AnnualPremium);
        Assert.Equal(0.00m, LastMovement(policy).Amount);
        Assert.Equal(MovementType.Endorsement, LastMovement(policy).Type);
    }

    [Fact]
    public void Endorsing_a_cancelled_policy()
    {
        var policy = NewPolicy();
        Cancel(policy, new DateOnly(2027, 6, 15));

        var ex = Fails(() => Endorse(policy, 300_000.00m, new DateOnly(2027, 6, 20)));

        Assert.Equal("POLICY_NOT_ACTIVE", ex.Code);
        Assert.Single(policy.Versions);
    }

    [Fact]
    public void Endorsing_an_expired_policy()
    {
        var policy = NewPolicy();

        var ex = Fails(() => Endorse(policy, 300_000.00m, new DateOnly(2027, 12, 14), new DateOnly(2027, 12, 15)));

        Assert.Equal("POLICY_NOT_ACTIVE", ex.Code);
    }

    [Fact]
    public void Endorsement_rule_order_not_active_before_range()
    {
        var policy = NewPolicy();
        Cancel(policy, new DateOnly(2027, 6, 15));

        var ex = Fails(() => Endorse(policy, 200_000.00m, new DateOnly(2027, 5, 31)));

        Assert.Equal("POLICY_NOT_ACTIVE", ex.Code);
    }

    [Fact]
    public void Endorsement_rule_order_range_before_sequence()
    {
        var policy = NewPolicy();
        Endorse(policy, 300_000.00m, new DateOnly(2027, 6, 15));

        // Yesterday is both in the past (range) and earlier than version 2 (sequence): range wins.
        var ex = Fails(() => Endorse(policy, 400_000.00m, new DateOnly(2027, 5, 31)));

        Assert.Equal("EFFECTIVE_DATE_OUT_OF_RANGE", ex.Code);
    }

    [Fact]
    public void Endorsement_rule_order_sequence_before_no_change()
    {
        var policy = NewPolicy();
        Endorse(policy, 300_000.00m, new DateOnly(2027, 6, 15));

        var ex = Fails(() => Endorse(policy, 300_000.00m, new DateOnly(2027, 6, 10)));

        Assert.Equal("EFFECTIVE_DATE_OUT_OF_SEQUENCE", ex.Code);
    }

    [Fact]
    public void Endorsement_rule_order_range_before_no_change()
    {
        var policy = NewPolicy();

        var ex = Fails(() => Endorse(policy, 200_000.00m, new DateOnly(2027, 12, 15)));

        Assert.Equal("EFFECTIVE_DATE_OUT_OF_RANGE", ex.Code);
    }

    // ---- policy-cancellation ----

    [Fact]
    public void Mid_term_cancellation()
    {
        var policy = NewPolicy();
        var before = policy.Version;

        Cancel(policy, new DateOnly(2027, 6, 15));

        Assert.True(policy.IsCancelled);
        Assert.Equal(new DateOnly(2027, 6, 15), policy.CancellationEffectiveDate);
        Assert.Equal(PolicyStatus.Cancelled, policy.StatusOn(Today));
        var movement = LastMovement(policy);
        Assert.Equal(MovementType.Cancellation, movement.Type);
        Assert.Equal(new DateOnly(2027, 6, 15), movement.EffectiveDate);
        Assert.Equal(-210.58m, movement.Amount);
        Assert.Equal("ana", movement.RecordedBy);
        Assert.Equal("Business closed", movement.Reason);
        Assert.Equal(RecordedAt, movement.RecordedAt);
        Assert.Equal(before + 1, policy.Version);
    }

    [Fact]
    public void Cancellation_after_an_endorsement_uses_the_premium_in_force()
    {
        var policy = NewPolicy();
        Endorse(policy, 300_000.00m, new DateOnly(2027, 6, 15));

        Cancel(policy, new DateOnly(2027, 9, 14));

        Assert.Equal(-158.79m, LastMovement(policy).Amount);
    }

    [Fact]
    public void Cancellation_before_the_term_starts_refunds_everything()
    {
        var policy = NewPolicy();

        Cancel(policy, new DateOnly(2026, 12, 15), new DateOnly(2026, 12, 10));

        Assert.Equal(-420.00m, LastMovement(policy).Amount);
        Assert.Equal(PolicyStatus.Cancelled, policy.StatusOn(new DateOnly(2026, 12, 10)));
    }

    [Fact]
    public void Cancellation_on_the_last_day_of_the_term()
    {
        var policy = NewPolicy();

        Cancel(policy, new DateOnly(2027, 12, 14));

        Assert.Equal(-1.15m, LastMovement(policy).Amount);
    }

    [Fact]
    public void Cancellation_in_a_366_day_term()
    {
        var policy = NewPolicy(start: new DateOnly(2027, 3, 1));
        Assert.Equal(new DateOnly(2028, 2, 29), policy.Term.End);
        Assert.Equal(366, policy.Term.Days);

        Cancel(policy, new DateOnly(2027, 9, 1), new DateOnly(2027, 8, 20));

        Assert.Equal(-208.85m, LastMovement(policy).Amount);
    }

    [Fact]
    public void Movement_references_the_version_in_force()
    {
        var policy = NewPolicy();
        Endorse(policy, 300_000.00m, new DateOnly(2027, 6, 15));

        Cancel(policy, new DateOnly(2027, 6, 20));

        Assert.Equal(2, policy.Versions.Count);
        Assert.Equal(2, LastMovement(policy).VersionNumber);
    }

    [Fact]
    public void Cancellation_effective_yesterday()
    {
        var policy = NewPolicy();

        var ex = Fails(() => Cancel(policy, new DateOnly(2027, 5, 31)));

        Assert.Equal("EFFECTIVE_DATE_OUT_OF_RANGE", ex.Code);
        Assert.False(policy.IsCancelled);
        AssertUnchanged(policy, 1, 1, policy.Version);
    }

    [Fact]
    public void Cancellation_effective_after_the_term_end()
    {
        var policy = NewPolicy();

        var ex = Fails(() => Cancel(policy, new DateOnly(2027, 12, 15)));

        Assert.Equal("EFFECTIVE_DATE_OUT_OF_RANGE", ex.Code);
    }

    [Fact]
    public void Cancellation_earlier_than_the_latest_endorsement()
    {
        var policy = NewPolicy();
        Endorse(policy, 300_000.00m, new DateOnly(2027, 6, 15));

        var ex = Fails(() => Cancel(policy, new DateOnly(2027, 6, 10)));

        Assert.Equal("EFFECTIVE_DATE_OUT_OF_SEQUENCE", ex.Code);
        Assert.False(policy.IsCancelled);
    }

    [Fact]
    public void Cancel_twice()
    {
        var policy = NewPolicy();
        Cancel(policy, new DateOnly(2027, 6, 15));
        var version = policy.Version;

        var ex = Fails(() => Cancel(policy, new DateOnly(2027, 6, 20)));

        Assert.Equal("POLICY_NOT_ACTIVE", ex.Code);
        Assert.Equal(1, policy.Movements.Count(m => m.Type == MovementType.Cancellation));
        Assert.Equal(version, policy.Version);
        Assert.Equal(new DateOnly(2027, 6, 15), policy.CancellationEffectiveDate);
    }

    [Fact]
    public void Cancel_an_expired_policy()
    {
        var policy = NewPolicy();

        var ex = Fails(() => Cancel(policy, new DateOnly(2027, 12, 14), new DateOnly(2027, 12, 15)));

        Assert.Equal("POLICY_NOT_ACTIVE", ex.Code);
        Assert.False(policy.IsCancelled);
    }

    [Fact]
    public void Cancellation_rule_order_not_active_before_range()
    {
        var policy = NewPolicy();
        Cancel(policy, new DateOnly(2027, 6, 15));

        var ex = Fails(() => Cancel(policy, new DateOnly(2027, 5, 31)));

        Assert.Equal("POLICY_NOT_ACTIVE", ex.Code);
    }

    [Fact]
    public void Cancellation_rule_order_range_before_sequence()
    {
        var policy = NewPolicy();
        Endorse(policy, 300_000.00m, new DateOnly(2027, 6, 15));

        var ex = Fails(() => Cancel(policy, new DateOnly(2027, 5, 31)));

        Assert.Equal("EFFECTIVE_DATE_OUT_OF_RANGE", ex.Code);
    }
}
