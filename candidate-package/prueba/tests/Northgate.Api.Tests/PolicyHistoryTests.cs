using System.Net;
using System.Text.Json;
using Northgate.Api.Tests.Infrastructure;
using Npgsql;

namespace Northgate.Api.Tests;

/// <summary>
/// specs/policy-history (status, detail, versions, movements), premium-ledger "Read requests do not need it"
/// and api-errors "Malformed number in the path" (task 8.1).
/// </summary>
[Collection(PostgresCollection.Name)]
public class PolicyHistoryTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() { NpgsqlConnection.ClearAllPools(); return Task.CompletedTask; }

    private async Task<ApiFactory> StartAsync() => new ApiFactory(await postgres.CreateDatabaseAsync());

    /// <summary>Issues NGC-2026-000001 (term 2026-12-15 to 2027-12-14, 200,000.00, premium 420.00) on 2026-12-10.</summary>
    private static async Task<string> IssueAsync(ApiFactory factory, HttpClient client)
    {
        factory.SetToday(2026, 12, 10);
        var quote = await client.CreateQuoteOkAsync(startDate: "2026-12-15");
        return (await client.IssueOkAsync(quote)).GetProperty("policyNumber").GetString()!;
    }

    // ---- Policy status ----

    [Fact]
    public async Task Policy_status_Last_day_of_the_term()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueAsync(factory, client);
        factory.SetToday(2027, 12, 14);

        var policy = await client.GetPolicyAsync(number);

        Assert.Equal("2026-12-15", policy.GetProperty("termStart").GetString());
        Assert.Equal("2027-12-14", policy.GetProperty("termEnd").GetString());
        Assert.Equal("Active", policy.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Policy_status_Day_after_the_term()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueAsync(factory, client);
        factory.SetToday(2027, 12, 15);

        Assert.Equal("Expired", (await client.GetPolicyAsync(number)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Policy_status_Issued_but_not_yet_started()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueAsync(factory, client);
        factory.SetToday(2026, 12, 10);

        var policy = await client.GetPolicyAsync(number);

        Assert.Equal("2026-12-15", policy.GetProperty("termStart").GetString());
        Assert.Equal("Active", policy.GetProperty("status").GetString());
    }

    // ---- Policy detail ----

    [Fact]
    public async Task Policy_detail_After_issue_and_one_endorsement()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueAsync(factory, client);
        factory.SetToday(2027, 6, 1);
        await client.EndorseOkAsync(number, newInsuredValue: 300_000.00m, effectiveDate: "2027-06-15");

        var policy = await client.GetPolicyAsync(number);

        Assert.Equal("NGC-2026-000001", policy.GetProperty("policyNumber").GetString());
        Assert.Equal("Q-2026-000001", policy.GetProperty("quoteNumber").GetString());
        Assert.Equal("Blue Fern Café", policy.GetProperty("businessName").GetString());
        Assert.Equal("RetailShop", policy.GetProperty("businessType").GetString());
        Assert.Equal(300_000.00m, policy.GetProperty("currentInsuredValue").GetDecimal());
        Assert.Equal(630.00m, policy.GetProperty("premiumInForce").GetDecimal());
        Assert.Equal(525.29m, policy.GetProperty("netPremiumCharged").GetDecimal());
    }

    [Fact]
    public async Task Policy_detail_After_cancellation()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueAsync(factory, client);
        factory.SetToday(2027, 6, 1);
        await client.EndorseOkAsync(number, newInsuredValue: 300_000.00m, effectiveDate: "2027-06-15");
        await client.CancelOkAsync(number, effectiveDate: "2027-09-14");

        var policy = await client.GetPolicyAsync(number);

        Assert.Equal("Cancelled", policy.GetProperty("status").GetString());
        Assert.Equal("2027-09-14", policy.GetProperty("cancellationEffectiveDate").GetString());
        Assert.Equal(630.00m, policy.GetProperty("premiumInForce").GetDecimal());
        Assert.Equal(366.50m, policy.GetProperty("netPremiumCharged").GetDecimal());
    }

    [Fact]
    public async Task Policy_detail_Unknown_policy()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/policies/NGC-2026-999999");

        await response.AssertProblemAsync(404, "NOT_FOUND");
    }

    // ---- Versions ----

    [Fact]
    public async Task Versions_Two_versions()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueAsync(factory, client);
        factory.SetToday(2027, 6, 1);
        await client.EndorseOkAsync(number, newInsuredValue: 300_000.00m, effectiveDate: "2027-06-15");

        var versions = (await client.GetPolicyAsync(number)).Versions();

        Assert.Equal(2, versions.Length);
        Assert.Equal([1, 2], versions.Select(v => v.GetProperty("versionNumber").GetInt32()));
        Assert.Equal("2026-12-15", versions[0].GetProperty("effectiveDate").GetString());
        Assert.Equal(200_000.00m, versions[0].GetProperty("insuredValue").GetDecimal());
        Assert.Equal(420.00m, versions[0].GetProperty("annualPremium").GetDecimal());
        Assert.Equal("2027-06-15", versions[1].GetProperty("effectiveDate").GetString());
        Assert.Equal(300_000.00m, versions[1].GetProperty("insuredValue").GetDecimal());
        Assert.Equal(630.00m, versions[1].GetProperty("annualPremium").GetDecimal());
        foreach (var v in versions)
        {
            Assert.True(v.GetProperty("recordedAt").GetDateTimeOffset() > DateTimeOffset.MinValue);
            Assert.False(string.IsNullOrWhiteSpace(v.GetProperty("recordedBy").GetString()));
        }
    }

    // ---- Premium movements ----

    [Fact]
    public async Task Premium_movements_Full_movement_history()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueAsync(factory, client);
        factory.SetToday(2027, 6, 1);
        await client.EndorseOkAsync(number, newInsuredValue: 300_000.00m, effectiveDate: "2027-06-15");
        await client.CancelOkAsync(number, effectiveDate: "2027-09-14");

        var movements = (await client.GetPolicyAsync(number)).GetProperty("movements").EnumerateArray().ToArray();

        Assert.Equal(3, movements.Length);
        Assert.Equal(["Issue", "Endorsement", "Cancellation"], movements.Select(m => m.GetProperty("type").GetString()));
        Assert.Equal(["2026-12-15", "2027-06-15", "2027-09-14"], movements.Select(m => m.GetProperty("effectiveDate").GetString()));
        Assert.Equal([420.00m, 105.29m, -158.79m], movements.Select(m => m.GetProperty("amount").GetDecimal()));
        foreach (var m in movements)
        {
            Assert.False(string.IsNullOrWhiteSpace(m.GetProperty("recordedBy").GetString()));
            Assert.True(m.GetProperty("recordedAt").GetDateTimeOffset() > DateTimeOffset.MinValue);
            Assert.False(string.IsNullOrWhiteSpace(m.GetProperty("reason").GetString()));
        }
    }

    // ---- premium-ledger ----

    [Fact]
    public async Task Premium_ledger_Read_requests_do_not_need_it()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await IssueAsync(factory, client);

        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/policies/{number}");
        Assert.False(request.Headers.Contains("X-Agent-Name"));
        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ---- api-errors ----

    [Fact]
    public async Task Api_errors_Malformed_number_in_the_path()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/policies/ABC");

        await response.AssertProblemAsync(404, "NOT_FOUND");
    }
}
