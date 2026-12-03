using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Northgate.Api.Tests.Infrastructure;
using Npgsql;

namespace Northgate.Api.Tests;

/// <summary>
/// specs/policy-endorsement, specs/policy-cancellation, the endorsement and cancellation scenarios of premium-ledger
/// (recorded fields, recording time, failure leaves nothing behind, blank header) and api-errors "Unknown policy" (task 7.1).
/// Domain amounts and rule order are covered by Northgate.Domain.Tests.PolicyChangeTests.
/// </summary>
[Collection(PostgresCollection.Name)]
public class PolicyChangeTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() { NpgsqlConnection.ClearAllPools(); return Task.CompletedTask; }

    private string _db = null!;

    private async Task<ApiFactory> StartAsync()
    {
        _db = await postgres.CreateDatabaseAsync();
        return new ApiFactory(_db);
    }

    /// <summary>Issues NGC-2026-000001 (RetailShop 200,000.00, term 2026-12-15 to 2027-12-14, premium 420.00) on 2026-12-10, then moves the clock.</summary>
    private static async Task<string> IssueStandardPolicyAsync(ApiFactory factory, HttpClient client, int year = 2027, int month = 6, int day = 1)
    {
        factory.SetToday(2026, 12, 10);
        var quote = await client.CreateQuoteOkAsync(startDate: "2026-12-15");
        var policy = await client.IssueOkAsync(quote);
        factory.SetToday(year, month, day);
        return policy.GetProperty("policyNumber").GetString()!;
    }

    private static void AssertMovement(JsonElement movement, string type, int version, string effective, decimal amount, string by, string reason)
    {
        Assert.Equal(type, movement.GetProperty("type").GetString());
        Assert.Equal(version, movement.GetProperty("versionNumber").GetInt32());
        Assert.Equal(effective, movement.GetProperty("effectiveDate").GetString());
        Assert.Equal(amount, movement.GetProperty("amount").GetDecimal());
        Assert.Equal(by, movement.GetProperty("recordedBy").GetString());
        Assert.Equal(reason, movement.GetProperty("reason").GetString());
    }

    // ---- policy-endorsement ----

    [Fact]
    public async Task Increase()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);

        var response = await client.EndorseAsync(number, "ana", 300_000.00m, "2027-06-15", "New stock");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var policy = await response.ReadJsonAsync();
        var version = policy.Version(2);
        Assert.Equal("2027-06-15", version.GetProperty("effectiveDate").GetString());
        Assert.Equal(300_000.00m, version.GetProperty("insuredValue").GetDecimal());
        Assert.Equal(630.00m, version.GetProperty("annualPremium").GetDecimal());
        Assert.Equal(300_000.00m, policy.GetProperty("currentInsuredValue").GetDecimal());
        Assert.Equal(630.00m, policy.GetProperty("premiumInForce").GetDecimal());
        Assert.Equal(2, policy.Versions().Length);
        var movement = Assert.Single(policy.Movements("Endorsement"));
        AssertMovement(movement, "Endorsement", 2, "2027-06-15", 105.29m, "ana", "New stock");
        Assert.Equal(525.29m, policy.GetProperty("netPremiumCharged").GetDecimal());
        Assert.Equal(2, await PolicyApi.CountAsync(_db, "PolicyVersions"));
        Assert.Equal(2, await PolicyApi.CountAsync(_db, "PremiumMovements"));
    }

    [Fact]
    public async Task Decrease_gives_a_return_premium()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);

        var policy = await client.EndorseOkAsync(number, newInsuredValue: 100_000.00m);

        Assert.Equal(210.00m, policy.Version(2).GetProperty("annualPremium").GetDecimal());
        Assert.Equal(-105.29m, Assert.Single(policy.Movements("Endorsement")).GetProperty("amount").GetDecimal());
    }

    [Fact]
    public async Task Increase_crossing_the_large_value_threshold()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);

        var policy = await client.EndorseOkAsync(number, newInsuredValue: 600_000.00m);

        Assert.Equal(1_386.00m, policy.Version(2).GetProperty("annualPremium").GetDecimal());
        Assert.Equal(484.32m, Assert.Single(policy.Movements("Endorsement")).GetProperty("amount").GetDecimal());
    }

    [Fact]
    public async Task Effective_on_the_last_day_of_the_term()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);

        var policy = await client.EndorseOkAsync(number, newInsuredValue: 300_000.00m, effectiveDate: "2027-12-14");

        Assert.Equal(0.58m, Assert.Single(policy.Movements("Endorsement")).GetProperty("amount").GetDecimal());
    }

    [Fact]
    public async Task Effective_on_the_start_date_of_a_policy_not_yet_started()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client, 2026, 12, 10);

        var policy = await client.EndorseOkAsync(number, newInsuredValue: 300_000.00m, effectiveDate: "2026-12-15");

        Assert.Equal(210.00m, Assert.Single(policy.Movements("Endorsement")).GetProperty("amount").GetDecimal());
    }

    [Fact]
    public async Task Second_endorsement()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);
        await client.EndorseOkAsync(number, newInsuredValue: 300_000.00m, effectiveDate: "2027-06-15");

        var policy = await client.EndorseOkAsync(number, newInsuredValue: 400_000.00m, effectiveDate: "2027-09-14");

        Assert.Equal(840.00m, policy.Version(3).GetProperty("annualPremium").GetDecimal());
        var second = policy.Movements("Endorsement").Single(m => m.GetProperty("versionNumber").GetInt32() == 3);
        Assert.Equal(52.93m, second.GetProperty("amount").GetDecimal());
    }

    [Fact]
    public async Task Endorsement_effective_yesterday()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);

        var response = await client.EndorseAsync(number, effectiveDate: "2027-05-31");

        await response.AssertProblemAsync(422, "EFFECTIVE_DATE_OUT_OF_RANGE");
        Assert.Equal(1, await PolicyApi.CountAsync(_db, "PolicyVersions"));
        Assert.Equal(1, await PolicyApi.CountAsync(_db, "PremiumMovements"));
    }

    [Fact]
    public async Task Endorsement_effective_after_the_term_end()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);

        var response = await client.EndorseAsync(number, effectiveDate: "2027-12-15");

        await response.AssertProblemAsync(422, "EFFECTIVE_DATE_OUT_OF_RANGE");
    }

    [Fact]
    public async Task Endorsement_effective_before_the_term_start()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client, 2026, 12, 10);

        var response = await client.EndorseAsync(number, effectiveDate: "2026-12-12");

        await response.AssertProblemAsync(422, "EFFECTIVE_DATE_OUT_OF_RANGE");
    }

    [Fact]
    public async Task Endorsement_earlier_than_the_latest_version()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);
        await client.EndorseOkAsync(number, newInsuredValue: 300_000.00m, effectiveDate: "2027-06-15");

        var response = await client.EndorseAsync(number, newInsuredValue: 400_000.00m, effectiveDate: "2027-06-10");

        await response.AssertProblemAsync(422, "EFFECTIVE_DATE_OUT_OF_SEQUENCE");
        Assert.Equal(2, await PolicyApi.CountAsync(_db, "PolicyVersions"));
    }

    [Fact]
    public async Task Endorsement_same_date_as_the_latest_version()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);
        await client.EndorseOkAsync(number, newInsuredValue: 300_000.00m, effectiveDate: "2027-06-15");

        var policy = await client.EndorseOkAsync(number, newInsuredValue: 400_000.00m, effectiveDate: "2027-06-15");

        Assert.Equal(3, policy.Versions().Length);
        var third = policy.Movements("Endorsement").Single(m => m.GetProperty("versionNumber").GetInt32() == 3);
        Assert.Equal(105.29m, third.GetProperty("amount").GetDecimal());
    }

    [Fact]
    public async Task Same_insured_value()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);

        var response = await client.EndorseAsync(number, newInsuredValue: 200_000.00m);

        await response.AssertProblemAsync(422, "NO_CHANGE");
        Assert.Equal(1, await PolicyApi.CountAsync(_db, "PolicyVersions"));
    }

    [Fact]
    public async Task Both_premiums_at_the_minimum()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        factory.SetToday(2026, 12, 10);
        var quote = await client.CreateQuoteOkAsync(businessType: "Office", insuredValue: 50_000.00m, startDate: "2026-12-15");
        var number = (await client.IssueOkAsync(quote)).GetProperty("policyNumber").GetString()!;

        var policy = await client.EndorseOkAsync(number, newInsuredValue: 60_000.00m, effectiveDate: "2026-12-20");

        Assert.Equal(150.00m, policy.Version(2).GetProperty("annualPremium").GetDecimal());
        Assert.Equal(0.00m, Assert.Single(policy.Movements("Endorsement")).GetProperty("amount").GetDecimal());
    }

    [Fact]
    public async Task Endorsing_a_cancelled_policy()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);
        await client.CancelOkAsync(number, effectiveDate: "2027-06-15");

        var response = await client.EndorseAsync(number);

        await response.AssertProblemAsync(422, "POLICY_NOT_ACTIVE");
    }

    [Fact]
    public async Task Endorsing_an_expired_policy()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client, 2027, 12, 15);

        var response = await client.EndorseAsync(number, effectiveDate: "2027-12-14");

        await response.AssertProblemAsync(422, "POLICY_NOT_ACTIVE");
    }

    [Fact]
    public async Task Endorsement_insured_value_out_of_range()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);

        var response = await client.EndorseAsync(number, newInsuredValue: 9_999.99m);

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.Contains("OUT_OF_RANGE", problem.FieldErrorCodes("newInsuredValue"));
    }

    [Fact]
    public async Task Endorsement_missing_reason()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);

        var response = await client.EndorseAsync(number, reason: QuoteApi.Omit);

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.Contains("REQUIRED", problem.FieldErrorCodes("reason"));
    }

    [Fact]
    public async Task Endorsement_missing_effective_date()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);

        var response = await client.EndorseAsync(number, effectiveDate: QuoteApi.Omit);

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.Contains("REQUIRED", problem.FieldErrorCodes("effectiveDate"));
    }

    [Fact]
    public async Task Endorsement_reason_length_boundaries()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);

        var tooShort = await client.EndorseAsync(number, newInsuredValue: 300_000.00m, reason: new string('a', 2));
        Assert.Contains("TOO_SHORT", (await tooShort.AssertProblemAsync(400, "VALIDATION_FAILED")).FieldErrorCodes("reason"));

        var tooLong = await client.EndorseAsync(number, newInsuredValue: 300_000.00m, reason: new string('a', 501));
        Assert.Contains("TOO_LONG", (await tooLong.AssertProblemAsync(400, "VALIDATION_FAILED")).FieldErrorCodes("reason"));

        Assert.Equal(HttpStatusCode.OK, (await client.EndorseAsync(number, newInsuredValue: 300_000.00m, reason: new string('a', 3))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.EndorseAsync(number, newInsuredValue: 400_000.00m, reason: new string('b', 500))).StatusCode);
    }

    [Fact]
    public async Task Endorsement_validation_comes_before_business_rules()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);
        await client.CancelOkAsync(number, effectiveDate: "2027-06-15");

        var response = await client.EndorseAsync(number, reason: QuoteApi.Omit);

        await response.AssertProblemAsync(400, "VALIDATION_FAILED");
    }

    // ---- policy-cancellation ----

    [Fact]
    public async Task Mid_term_cancellation()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);

        var response = await client.CancelAsync(number, "ana", "2027-06-15", "Business closed");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var policy = await response.ReadJsonAsync();
        Assert.Equal("Cancelled", policy.GetProperty("status").GetString());
        Assert.Equal("2027-06-15", policy.GetProperty("cancellationEffectiveDate").GetString());
        var movement = Assert.Single(policy.Movements("Cancellation"));
        AssertMovement(movement, "Cancellation", 1, "2027-06-15", -210.58m, "ana", "Business closed");
        Assert.Equal(209.42m, policy.GetProperty("netPremiumCharged").GetDecimal());
        Assert.Equal("Cancelled", (await client.GetPolicyAsync(number)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Cancellation_after_an_endorsement_uses_the_premium_in_force()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);
        await client.EndorseOkAsync(number, newInsuredValue: 300_000.00m, effectiveDate: "2027-06-15");

        var policy = await client.CancelOkAsync(number, effectiveDate: "2027-09-14");

        Assert.Equal(-158.79m, Assert.Single(policy.Movements("Cancellation")).GetProperty("amount").GetDecimal());
    }

    [Fact]
    public async Task Cancellation_before_the_term_starts_refunds_everything()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client, 2026, 12, 10);

        var policy = await client.CancelOkAsync(number, effectiveDate: "2026-12-15");

        Assert.Equal(-420.00m, Assert.Single(policy.Movements("Cancellation")).GetProperty("amount").GetDecimal());
        Assert.Equal("Cancelled", policy.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Cancellation_on_the_last_day_of_the_term()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);

        var policy = await client.CancelOkAsync(number, effectiveDate: "2027-12-14");

        Assert.Equal(-1.15m, Assert.Single(policy.Movements("Cancellation")).GetProperty("amount").GetDecimal());
    }

    [Fact]
    public async Task Cancellation_in_a_366_day_term()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        factory.SetToday(2027, 2, 20);
        var quote = await client.CreateQuoteOkAsync(startDate: "2027-03-01");
        var number = (await client.IssueOkAsync(quote)).GetProperty("policyNumber").GetString()!;
        factory.SetToday(2027, 8, 20);

        var policy = await client.CancelOkAsync(number, effectiveDate: "2027-09-01");

        Assert.Equal("2028-02-29", policy.GetProperty("termEnd").GetString());
        Assert.Equal(-208.85m, Assert.Single(policy.Movements("Cancellation")).GetProperty("amount").GetDecimal());
    }

    [Fact]
    public async Task Movement_references_the_version_in_force()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);
        await client.EndorseOkAsync(number, newInsuredValue: 300_000.00m, effectiveDate: "2027-06-15");

        var policy = await client.CancelOkAsync(number, effectiveDate: "2027-06-20");

        Assert.Equal(2, policy.Versions().Length);
        Assert.Equal(2, await PolicyApi.CountAsync(_db, "PolicyVersions"));
        Assert.Equal(2, Assert.Single(policy.Movements("Cancellation")).GetProperty("versionNumber").GetInt32());
    }

    [Fact]
    public async Task Cancellation_effective_yesterday()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);

        var response = await client.CancelAsync(number, effectiveDate: "2027-05-31");

        await response.AssertProblemAsync(422, "EFFECTIVE_DATE_OUT_OF_RANGE");
        Assert.Equal("Active", (await client.GetPolicyAsync(number)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Cancellation_effective_after_the_term_end()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);

        var response = await client.CancelAsync(number, effectiveDate: "2027-12-15");

        await response.AssertProblemAsync(422, "EFFECTIVE_DATE_OUT_OF_RANGE");
    }

    [Fact]
    public async Task Cancellation_earlier_than_the_latest_endorsement()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);
        await client.EndorseOkAsync(number, newInsuredValue: 300_000.00m, effectiveDate: "2027-06-15");

        var response = await client.CancelAsync(number, effectiveDate: "2027-06-10");

        await response.AssertProblemAsync(422, "EFFECTIVE_DATE_OUT_OF_SEQUENCE");
    }

    [Fact]
    public async Task Cancel_twice()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);
        await client.CancelOkAsync(number, effectiveDate: "2027-06-15");

        var response = await client.CancelAsync(number, effectiveDate: "2027-06-20");

        await response.AssertProblemAsync(422, "POLICY_NOT_ACTIVE");
        var policy = await client.GetPolicyAsync(number);
        Assert.Single(policy.Movements("Cancellation"));
        Assert.Equal("2027-06-15", policy.GetProperty("cancellationEffectiveDate").GetString());
    }

    [Fact]
    public async Task Cancel_an_expired_policy()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client, 2027, 12, 15);

        var response = await client.CancelAsync(number, effectiveDate: "2027-12-14");

        await response.AssertProblemAsync(422, "POLICY_NOT_ACTIVE");
    }

    [Fact]
    public async Task Cancellation_missing_reason()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);

        var response = await client.CancelAsync(number, reason: QuoteApi.Omit);

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.Contains("REQUIRED", problem.FieldErrorCodes("reason"));
        Assert.Equal("Active", (await client.GetPolicyAsync(number)).GetProperty("status").GetString());
    }

    // ---- premium-ledger: endorsement variants ----

    [Fact]
    public async Task Recorded_fields_of_the_endorsement_movement()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);
        factory.Time.SetUtcNow(new DateTimeOffset(2027, 6, 1, 14, 30, 0, TimeSpan.Zero));

        var policy = await client.EndorseOkAsync(number, "ana", 300_000.00m, "2027-06-15", "New stock");

        var movement = Assert.Single(policy.Movements("Endorsement"));
        AssertMovement(movement, "Endorsement", 2, "2027-06-15", 105.29m, "ana", "New stock");
        Assert.Equal(new DateTimeOffset(2027, 6, 1, 14, 30, 0, TimeSpan.Zero), movement.GetProperty("recordedAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Recording_time_is_not_taken_from_the_client_on_endorsement()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);
        factory.Time.SetUtcNow(new DateTimeOffset(2027, 6, 1, 14, 30, 0, TimeSpan.Zero));

        var response = await client.PostJsonAsync($"/api/policies/{number}/endorsements",
            """{"newInsuredValue":300000.00,"effectiveDate":"2027-06-15","reason":"New stock","recordedAt":"2000-01-01T00:00:00Z"}""", "ana");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var movement = Assert.Single((await response.ReadJsonAsync()).Movements("Endorsement"));
        Assert.Equal(new DateTimeOffset(2027, 6, 1, 14, 30, 0, TimeSpan.Zero), movement.GetProperty("recordedAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Recording_time_is_not_taken_from_the_client_on_cancellation()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);
        factory.Time.SetUtcNow(new DateTimeOffset(2027, 6, 1, 14, 30, 0, TimeSpan.Zero));

        var response = await client.PostJsonAsync($"/api/policies/{number}/cancellation",
            """{"effectiveDate":"2027-06-15","reason":"Business closed","recordedAt":"2000-01-01T00:00:00Z"}""", "ana");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var movement = Assert.Single((await response.ReadJsonAsync()).Movements("Cancellation"));
        Assert.Equal(new DateTimeOffset(2027, 6, 1, 14, 30, 0, TimeSpan.Zero), movement.GetProperty("recordedAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Blank_header_on_cancellation()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(factory, client);

        var response = await client.CancelAsync(number, agent: "   ");

        await response.AssertProblemAsync(400, "AGENT_REQUIRED");
        Assert.Equal(1, await PolicyApi.CountAsync(_db, "PremiumMovements"));
        Assert.Equal("Active", (await client.GetPolicyAsync(number)).GetProperty("status").GetString());
    }

    // ---- api-errors: Unknown policy ----

    [Fact]
    public async Task Unknown_policy_on_endorsement()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        factory.SetToday(2027, 6, 1);

        var response = await client.EndorseAsync("NGC-2026-999999");

        await response.AssertProblemAsync(404, "NOT_FOUND");
    }

    [Fact]
    public async Task Unknown_policy_on_cancellation()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        factory.SetToday(2027, 6, 1);

        var response = await client.CancelAsync("NGC-2026-999999");

        await response.AssertProblemAsync(404, "NOT_FOUND");
    }

    // ---- premium-ledger: Atomic recording ----

    private sealed class FailOnMovementInsert : DbCommandInterceptor
    {
        public volatile bool Enabled;

        private void Check(DbCommand command)
        {
            if (Enabled && command.CommandText.Contains("INSERT INTO \"PremiumMovements\"", StringComparison.Ordinal))
                throw new InvalidOperationException("injected failure");
        }

        public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result) { Check(command); return result; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        { Check(command); return ValueTask.FromResult(result); }

        public override InterceptionResult<int> NonQueryExecuting(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result) { Check(command); return result; }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        { Check(command); return ValueTask.FromResult(result); }
    }

    [Fact]
    public async Task Failure_leaves_nothing_behind_on_endorsement()
    {
        _db = await postgres.CreateDatabaseAsync();
        var interceptor = new FailOnMovementInsert();
        await using var baseFactory = new ApiFactory(_db);
        await using var factory = baseFactory.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<IInterceptor>(interceptor)));
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(baseFactory, client);
        var tokenBefore = await PolicyApi.ScalarAsync<int>(_db, "SELECT \"Version\" FROM \"Policies\"");
        interceptor.Enabled = true;

        var failed = await client.EndorseAsync(number, newInsuredValue: 300_000.00m);

        await failed.AssertProblemAsync(500, "INTERNAL_ERROR");
        Assert.Equal(1, await PolicyApi.CountAsync(_db, "PolicyVersions"));
        Assert.Equal(1, await PolicyApi.CountAsync(_db, "PremiumMovements"));
        Assert.Equal(tokenBefore, await PolicyApi.ScalarAsync<int>(_db, "SELECT \"Version\" FROM \"Policies\""));
        interceptor.Enabled = false;
        var policy = await client.GetPolicyAsync(number);
        Assert.Equal(420.00m, policy.GetProperty("premiumInForce").GetDecimal());
        Assert.Equal(200_000.00m, policy.GetProperty("currentInsuredValue").GetDecimal());
        Assert.Single(policy.Versions());

        // The same request succeeds once the failure is gone.
        Assert.Equal(HttpStatusCode.OK, (await client.EndorseAsync(number, newInsuredValue: 300_000.00m)).StatusCode);
    }

    [Fact]
    public async Task Failure_leaves_nothing_behind_on_cancellation()
    {
        _db = await postgres.CreateDatabaseAsync();
        var interceptor = new FailOnMovementInsert();
        await using var baseFactory = new ApiFactory(_db);
        await using var factory = baseFactory.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<IInterceptor>(interceptor)));
        using var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(baseFactory, client);
        interceptor.Enabled = true;

        var failed = await client.CancelAsync(number);

        await failed.AssertProblemAsync(500, "INTERNAL_ERROR");
        Assert.Equal(1, await PolicyApi.CountAsync(_db, "PremiumMovements"));
        Assert.Equal(0, await PolicyApi.CountAsync(_db, "Policies", "\"IsCancelled\""));
        interceptor.Enabled = false;
        var policy = await client.GetPolicyAsync(number);
        Assert.Equal("Active", policy.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.OK, (await client.CancelAsync(number)).StatusCode);
    }

    // ---- Concurrent changes to a policy ----

    /// <summary>
    /// Forces two requests to overlap: once armed, the first read of the Policies table by each of the first two distinct
    /// DbContexts waits (at most 5 s) until both have read, so both work from the same policy version.
    /// If the implementation serializes requests with a lock the wait times out and the requests run one after the other.
    /// </summary>
    private sealed class OverlapPolicyReads : DbCommandInterceptor
    {
        public volatile bool Armed;
        private readonly ConcurrentDictionary<DbContext, byte> _arrived = new();
        private readonly TaskCompletionSource _both = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command,
            CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (Armed && eventData.Context is { } context && !_both.Task.IsCompleted
                && command.CommandText.Contains("FROM \"Policies\"", StringComparison.Ordinal))
            {
                _arrived.TryAdd(context, 0);
                if (_arrived.Count >= 2) _both.TrySetResult();
                await Task.WhenAny(_both.Task, Task.Delay(TimeSpan.FromSeconds(5), CancellationToken.None));
            }
            return result;
        }
    }

    private async Task<(ApiFactory Factory, HttpClient Client, string Number)> StartOverlappingAsync(OverlapPolicyReads overlap)
    {
        _db = await postgres.CreateDatabaseAsync();
        var baseFactory = new ApiFactory(_db);
        var factory = baseFactory.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<IInterceptor>(overlap)));
        var client = factory.CreateClient();
        var number = await IssueStandardPolicyAsync(baseFactory, client);
        overlap.Armed = true;
        return (baseFactory, client, number);
    }

    [Fact]
    public async Task Two_endorsements_at_once()
    {
        var overlap = new OverlapPolicyReads();
        var (factory, client, number) = await StartOverlappingAsync(overlap);
        await using var _ = factory;
        using var __ = client;

        var responses = await Task.WhenAll(
            client.EndorseAsync(number, "ana", 300_000.00m, "2027-06-15", "New stock"),
            client.EndorseAsync(number, "luis", 400_000.00m, "2027-06-15", "More stock"));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        var loser = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        await loser.AssertProblemAsync(409, "CONFLICT");
        Assert.Equal(2, await PolicyApi.CountAsync(_db, "PolicyVersions"));
        Assert.Equal(2, await PolicyApi.CountAsync(_db, "PremiumMovements"));
        var policy = await client.GetPolicyAsync(number);
        Assert.Single(policy.Movements("Endorsement"));
        Assert.Equal(2, policy.Versions().Length);
    }

    [Fact]
    public async Task Endorsement_and_cancellation_at_once()
    {
        var overlap = new OverlapPolicyReads();
        var (factory, client, number) = await StartOverlappingAsync(overlap);
        await using var _ = factory;
        using var __ = client;

        var responses = await Task.WhenAll(
            client.EndorseAsync(number, "ana", 300_000.00m, "2027-06-15", "New stock"),
            client.CancelAsync(number, "luis", "2027-06-15", "Business closed"));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        var loser = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        await loser.AssertProblemAsync(409, "CONFLICT");
        Assert.Equal(2, await PolicyApi.CountAsync(_db, "PremiumMovements"));
        var policy = await client.GetPolicyAsync(number);
        var endorsed = policy.Movements("Endorsement").Length;
        var cancelled = policy.Movements("Cancellation").Length;
        Assert.Equal(1, endorsed + cancelled);
        Assert.Equal(endorsed == 1 ? 2 : 1, policy.Versions().Length);
        Assert.Equal(cancelled == 1 ? "Cancelled" : "Active", policy.GetProperty("status").GetString());
    }
}
