using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Northgate.Api.Tests.Infrastructure;
using Npgsql;

namespace Northgate.Api.Tests;

/// <summary>
/// specs/policy-issuance, the issue-related scenarios of premium-ledger (record content, append-only, missing header, atomic recording),
/// api-errors ("Business-rule error shape", "Unknown quote on issue") and quote-management (Issued status), task 6.1.
/// </summary>
[Collection(PostgresCollection.Name)]
public class PolicyIssuanceTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => Task.CompletedTask;

    // Each test uses its own database; release pooled connections so the server connection limit is not exhausted.
    public Task DisposeAsync() { NpgsqlConnection.ClearAllPools(); return Task.CompletedTask; }

    private string _db = null!;

    private async Task<ApiFactory> StartAsync(int month = 12, int day = 1)
    {
        _db = await postgres.CreateDatabaseAsync();
        var factory = new ApiFactory(_db);
        factory.SetToday(2026, month, day);
        return factory;
    }

    private static async Task<string> ReviewQuoteAsync(HttpClient client) =>
        await client.CreateQuoteOkAsync("ana", businessType: "Office", insuredValue: 1_500_000.00m, startDate: "2026-12-15");

    // ---- Issue a policy from a valid quote ----

    [Fact]
    public async Task Policy_issued()
    {
        await using var factory = await StartAsync(12, 10);
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync("ana", "Blue Fern Café", "RetailShop", 200_000.00m, "2026-12-15");
        Assert.Equal("Q-2026-000001", number);

        var response = await client.IssueAsync(number, "luis");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/api/policies/NGC-2026-000001", response.Headers.Location?.OriginalString);
        var policy = await response.ReadJsonAsync();
        Assert.Equal("NGC-2026-000001", policy.GetProperty("policyNumber").GetString());
        Assert.Equal("Active", policy.GetProperty("status").GetString());
        Assert.Equal("2026-12-15", policy.GetProperty("termStart").GetString());
        Assert.Equal("2027-12-14", policy.GetProperty("termEnd").GetString());
        Assert.Equal(200_000.00m, policy.GetProperty("currentInsuredValue").GetDecimal());
        Assert.Equal(420.00m, policy.GetProperty("premiumInForce").GetDecimal());
        Assert.Equal("Q-2026-000001", policy.GetProperty("quoteNumber").GetString());
        Assert.Equal("luis", policy.GetProperty("issuedBy").GetString());

        var version = Assert.Single(policy.GetProperty("versions").EnumerateArray());
        Assert.Equal(1, version.GetProperty("versionNumber").GetInt32());
        Assert.Equal("2026-12-15", version.GetProperty("effectiveDate").GetString());
        Assert.Equal(200_000.00m, version.GetProperty("insuredValue").GetDecimal());
        Assert.Equal(420.00m, version.GetProperty("annualPremium").GetDecimal());

        var movement = Assert.Single(policy.GetProperty("movements").EnumerateArray());
        Assert.Equal("Issue", movement.GetProperty("type").GetString());
        Assert.Equal("2026-12-15", movement.GetProperty("effectiveDate").GetString());
        Assert.Equal(420.00m, movement.GetProperty("amount").GetDecimal());
        Assert.Equal("luis", movement.GetProperty("recordedBy").GetString());
        Assert.Equal("Issued from quote Q-2026-000001", movement.GetProperty("reason").GetString());

        var quote = await client.GetQuoteAsync(number);
        Assert.Equal("Issued", quote.GetProperty("status").GetString());
        Assert.Equal("NGC-2026-000001", quote.GetProperty("policyNumber").GetString());
    }

    [Fact]
    public async Task Policy_issued_one_transaction_writes_policy_version_movement_and_quote_mark()
    {
        await using var factory = await StartAsync(12, 10);
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync(startDate: "2026-12-15");

        await client.IssueOkAsync(number);

        Assert.Equal(1, await PolicyApi.CountAsync(_db, "Policies"));
        Assert.Equal(1, await PolicyApi.CountAsync(_db, "PolicyVersions"));
        Assert.Equal(1, await PolicyApi.CountAsync(_db, "PremiumMovements"));
    }

    [Fact]
    public async Task Policy_numbers_are_consecutive_per_year()
    {
        await using var factory = await StartAsync(12, 10);
        using var client = factory.CreateClient();
        var first = await client.CreateQuoteOkAsync(startDate: "2026-12-15");
        var second = await client.CreateQuoteOkAsync(startDate: "2026-12-16");

        var a = await client.IssueOkAsync(first);
        var b = await client.IssueOkAsync(second);

        Assert.Equal("NGC-2026-000001", a.GetProperty("policyNumber").GetString());
        Assert.Equal("NGC-2026-000002", b.GetProperty("policyNumber").GetString());
    }

    [Fact]
    public async Task Issue_on_the_last_valid_day()
    {
        await using var factory = await StartAsync(12, 1);
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync(startDate: "2026-12-31");
        factory.SetToday(2026, 12, 31);

        var response = await client.IssueAsync(number);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // ---- Expired quote cannot be issued ----

    [Fact]
    public async Task Issue_one_day_after_validity()
    {
        await using var factory = await StartAsync(12, 1);
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync(startDate: "2026-12-15");
        factory.SetToday(2027, 1, 1);

        var response = await client.IssueAsync(number);

        await response.AssertProblemAsync(422, "QUOTE_EXPIRED");
        Assert.Equal(0, await PolicyApi.CountAsync(_db, "Policies"));
    }

    // ---- api-errors ----

    [Fact]
    public async Task Business_rule_error_shape()
    {
        await using var factory = await StartAsync(12, 1);
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync(startDate: "2026-12-15");
        factory.SetToday(2027, 1, 1);

        var response = await client.IssueAsync(number);

        var problem = await response.AssertProblemAsync(422, "QUOTE_EXPIRED");
        Assert.Contains("2026-12-31", problem.GetProperty("detail").GetString()); // date the quote expired (ValidUntil); see ambiguity note
    }

    [Fact]
    public async Task Unknown_quote_on_issue()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.IssueAsync("Q-2026-999999");

        await response.AssertProblemAsync(404, "NOT_FOUND");
    }

    // ---- A quote becomes at most one policy ----

    [Fact]
    public async Task Second_issue()
    {
        await using var factory = await StartAsync(12, 10);
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync(startDate: "2026-12-15");
        await client.IssueOkAsync(number);

        var response = await client.IssueAsync(number);

        await response.AssertProblemAsync(422, "QUOTE_ALREADY_ISSUED");
        Assert.Equal(1, await PolicyApi.CountAsync(_db, "Policies"));
    }

    [Fact]
    public async Task Concurrent_issue()
    {
        await using var factory = await StartAsync(12, 10);
        using var client = factory.CreateClient();

        for (var round = 1; round <= 5; round++)
        {
            var number = await client.CreateQuoteOkAsync(startDate: "2026-12-15");
            var start = new TaskCompletionSource();
            var tasks = Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
            {
                await start.Task;
                return await client.IssueAsync(number);
            })).ToArray();
            start.SetResult();
            var responses = await Task.WhenAll(tasks);

            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
            var loser = responses.Single(r => r.StatusCode != HttpStatusCode.Created);
            if (loser.StatusCode == HttpStatusCode.Conflict) await loser.AssertProblemAsync(409, "CONFLICT");
            else await loser.AssertProblemAsync(422, "QUOTE_ALREADY_ISSUED");
            Assert.Equal(1, await PolicyApi.CountAsync(_db, "Policies", $"\"QuoteId\" = (SELECT \"Id\" FROM \"Quotes\" WHERE \"QuoteNumber\" = '{number}')"));
            Assert.Equal(round, await PolicyApi.CountAsync(_db, "Policies"));
        }
    }

    // ---- Review must be approved before issue ----

    [Fact]
    public async Task Pending_review()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await ReviewQuoteAsync(client);

        var response = await client.IssueAsync(number);

        await response.AssertProblemAsync(422, "QUOTE_REVIEW_REQUIRED");
        Assert.Equal(0, await PolicyApi.CountAsync(_db, "Policies"));
    }

    [Fact]
    public async Task Rejected()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await ReviewQuoteAsync(client);
        Assert.Equal(HttpStatusCode.OK, (await client.DecideAsync(number, "reject", "luis", "No fire inspection certificate")).StatusCode);

        var response = await client.IssueAsync(number);

        await response.AssertProblemAsync(422, "QUOTE_REVIEW_REQUIRED");
        Assert.Equal(0, await PolicyApi.CountAsync(_db, "Policies"));
    }

    [Fact]
    public async Task Approved()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await ReviewQuoteAsync(client);
        Assert.Equal(HttpStatusCode.OK, (await client.DecideAsync(number, "approve", "luis", "Sprinklers verified on site")).StatusCode);

        var response = await client.IssueAsync(number);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // ---- No backdated cover ----

    [Fact]
    public async Task Start_date_passed()
    {
        await using var factory = await StartAsync(12, 1);
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync(startDate: "2026-12-01");
        factory.SetToday(2026, 12, 2);

        var response = await client.IssueAsync(number);

        await response.AssertProblemAsync(422, "QUOTE_START_DATE_PASSED");
        Assert.Equal(0, await PolicyApi.CountAsync(_db, "Policies"));
    }

    [Fact]
    public async Task Start_date_is_today()
    {
        await using var factory = await StartAsync(12, 1);
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync(startDate: "2026-12-05");
        factory.SetToday(2026, 12, 5);

        var response = await client.IssueAsync(number);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // ---- Issue error precedence ----

    [Fact]
    public async Task Rejected_and_expired()
    {
        await using var factory = await StartAsync(12, 1);
        using var client = factory.CreateClient();
        var number = await ReviewQuoteAsync(client);
        Assert.Equal(HttpStatusCode.OK, (await client.DecideAsync(number, "reject", "luis", "No fire inspection certificate")).StatusCode);
        factory.SetToday(2027, 1, 5);

        var response = await client.IssueAsync(number);

        await response.AssertProblemAsync(422, "QUOTE_REVIEW_REQUIRED");
    }

    [Fact]
    public async Task Pending_review_and_expired()
    {
        await using var factory = await StartAsync(12, 1);
        using var client = factory.CreateClient();
        var number = await ReviewQuoteAsync(client);
        factory.SetToday(2027, 1, 5);

        var response = await client.IssueAsync(number);

        await response.AssertProblemAsync(422, "QUOTE_EXPIRED");
    }

    // ---- quote-management: status after issue ----

    [Fact]
    public async Task Issued_quote_is_never_shown_as_expired()
    {
        await using var factory = await StartAsync(12, 1);
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync(startDate: "2026-12-15");
        factory.SetToday(2026, 12, 10);
        var policy = await client.IssueOkAsync(number);
        factory.SetToday(2027, 1, 15);

        var quote = await client.GetQuoteAsync(number);

        Assert.Equal("Issued", quote.GetProperty("status").GetString());
        Assert.Equal(policy.GetProperty("policyNumber").GetString(), quote.GetProperty("policyNumber").GetString());
    }

    [Fact]
    public async Task List_quotes_with_status_Issued_filter_returns_the_issued_quote()
    {
        await using var factory = await StartAsync(12, 10);
        using var client = factory.CreateClient();
        var issued = await client.CreateQuoteOkAsync(startDate: "2026-12-15");
        await client.CreateQuoteOkAsync(startDate: "2026-12-16");
        await client.IssueOkAsync(issued);

        var response = await client.GetAsync("/api/quotes?status=Issued");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadJsonAsync();
        Assert.Equal(1, page.GetProperty("totalCount").GetInt32());
        var item = Assert.Single(page.GetProperty("items").EnumerateArray());
        Assert.Equal(issued, item.GetProperty("quoteNumber").GetString());
        Assert.Equal("Issued", item.GetProperty("status").GetString());
    }

    // ---- premium-ledger ----

    [Fact]
    public async Task Missing_header()
    {
        await using var factory = await StartAsync(12, 10);
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync(startDate: "2026-12-15");

        var response = await client.IssueAsync(number, agent: null);

        await response.AssertProblemAsync(400, "AGENT_REQUIRED");
        Assert.Equal(0, await PolicyApi.CountAsync(_db, "Policies"));
        Assert.Equal(0, await PolicyApi.CountAsync(_db, "PremiumMovements"));
    }

    [Fact]
    public async Task Recorded_fields_of_the_issue_movement()
    {
        await using var factory = await StartAsync(12, 9);
        factory.Time.SetUtcNow(new DateTimeOffset(2026, 12, 10, 9, 30, 0, TimeSpan.Zero));
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync(startDate: "2026-12-15");

        var policy = await client.IssueOkAsync(number, "luis");

        var movement = Assert.Single(policy.GetProperty("movements").EnumerateArray());
        Assert.Equal(new DateTimeOffset(2026, 12, 10, 9, 30, 0, TimeSpan.Zero), movement.GetProperty("recordedAt").GetDateTimeOffset());
        Assert.Equal("Issue", movement.GetProperty("type").GetString());
        Assert.Equal(1, movement.GetProperty("versionNumber").GetInt32());
        Assert.Equal("luis", movement.GetProperty("recordedBy").GetString());
    }

    [Fact]
    public async Task Recording_time_is_not_taken_from_the_client()
    {
        await using var factory = await StartAsync(12, 9);
        factory.Time.SetUtcNow(new DateTimeOffset(2026, 12, 10, 9, 30, 0, TimeSpan.Zero));
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync(startDate: "2026-12-15");

        var response = await client.PostJsonAsync("/api/policies",
            JsonSerializer.Serialize(new { quoteNumber = number, recordedAt = "2000-01-01T00:00:00Z" }), "luis");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var movement = Assert.Single((await response.ReadJsonAsync()).GetProperty("movements").EnumerateArray());
        Assert.Equal(new DateTimeOffset(2026, 12, 10, 9, 30, 0, TimeSpan.Zero), movement.GetProperty("recordedAt").GetDateTimeOffset());
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task No_update_or_delete_endpoint(string method)
    {
        await using var factory = await StartAsync(12, 10);
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync(startDate: "2026-12-15");
        var policy = await client.IssueOkAsync(number);
        var path = $"/api/policies/{policy.GetProperty("policyNumber").GetString()}/movements";

        var request = new HttpRequestMessage(new HttpMethod(method), path) { Content = new StringContent("{}", Encoding.UTF8, "application/json") };
        request.Headers.TryAddWithoutValidation("X-Agent-Name", "luis");
        var response = await client.SendAsync(request);

        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
        Assert.Equal(1, await PolicyApi.CountAsync(_db, "PremiumMovements"));
        Assert.Equal(420.00m, await PolicyApi.ScalarAsync<decimal>(_db, "SELECT \"Amount\" FROM \"PremiumMovements\""));
    }

    private async Task IssueOneAsync()
    {
        await using var factory = new ApiFactory(_db);
        factory.SetToday(2026, 12, 10);
        using var client = factory.CreateClient();
        await client.IssueOkAsync(await client.CreateQuoteOkAsync(startDate: "2026-12-15"));
    }

    private static void AssertAppendOnlyError(PostgresException ex)
    {
        Assert.Equal("P0001", ex.SqlState); // raise_exception (D5)
        Assert.Contains("premium movements are append-only", ex.MessageText);
    }

    [Fact]
    public async Task Database_rejects_an_update()
    {
        _db = await postgres.CreateDatabaseAsync();
        await IssueOneAsync();

        var ex = await Assert.ThrowsAsync<PostgresException>(() =>
            PolicyApi.ExecuteAsync(_db, "UPDATE \"PremiumMovements\" SET \"Amount\" = 1.00"));

        AssertAppendOnlyError(ex);
        Assert.Equal(420.00m, await PolicyApi.ScalarAsync<decimal>(_db, "SELECT \"Amount\" FROM \"PremiumMovements\""));
    }

    [Fact]
    public async Task Database_rejects_a_delete()
    {
        _db = await postgres.CreateDatabaseAsync();
        await IssueOneAsync();

        var ex = await Assert.ThrowsAsync<PostgresException>(() =>
            PolicyApi.ExecuteAsync(_db, "DELETE FROM \"PremiumMovements\""));

        AssertAppendOnlyError(ex);
        Assert.Equal(1, await PolicyApi.CountAsync(_db, "PremiumMovements"));
    }

    [Fact]
    public async Task Database_rejects_a_truncate()
    {
        _db = await postgres.CreateDatabaseAsync();
        await IssueOneAsync();

        var ex = await Assert.ThrowsAsync<PostgresException>(() =>
            PolicyApi.ExecuteAsync(_db, "TRUNCATE \"PremiumMovements\""));

        AssertAppendOnlyError(ex);
        Assert.Equal(1, await PolicyApi.CountAsync(_db, "PremiumMovements"));
    }

    // ---- Atomic recording (issue variant of "Failure leaves nothing behind") ----

    private sealed class FailOnMovementInsert : DbCommandInterceptor
    {
        public volatile bool Enabled = true;

        private void Check(System.Data.Common.DbCommand command)
        {
            if (Enabled && command.CommandText.Contains("INSERT INTO \"PremiumMovements\"", StringComparison.Ordinal))
                throw new InvalidOperationException("injected failure");
        }

        public override InterceptionResult<System.Data.Common.DbDataReader> ReaderExecuting(System.Data.Common.DbCommand command,
            CommandEventData eventData, InterceptionResult<System.Data.Common.DbDataReader> result) { Check(command); return result; }

        public override ValueTask<InterceptionResult<System.Data.Common.DbDataReader>> ReaderExecutingAsync(System.Data.Common.DbCommand command,
            CommandEventData eventData, InterceptionResult<System.Data.Common.DbDataReader> result, CancellationToken cancellationToken = default)
        { Check(command); return ValueTask.FromResult(result); }

        public override InterceptionResult<int> NonQueryExecuting(System.Data.Common.DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result) { Check(command); return result; }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(System.Data.Common.DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        { Check(command); return ValueTask.FromResult(result); }
    }

    [Fact]
    public async Task Failure_leaves_nothing_behind_on_issue()
    {
        await using var baseFactory = await StartAsync(12, 10);
        var interceptor = new FailOnMovementInsert();
        await using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureServices(s => s.AddSingleton<IInterceptor>(interceptor)));
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync(startDate: "2026-12-15");

        var failed = await client.IssueAsync(number);

        await failed.AssertProblemAsync(500, "INTERNAL_ERROR");
        Assert.Equal(0, await PolicyApi.CountAsync(_db, "Policies"));
        Assert.Equal(0, await PolicyApi.CountAsync(_db, "PolicyVersions"));
        Assert.Equal(0, await PolicyApi.CountAsync(_db, "PremiumMovements"));
        Assert.Equal("Open", (await client.GetQuoteAsync(number)).GetProperty("status").GetString());

        // The policy number was not consumed (D6: a rolled-back transaction does not use up the number).
        interceptor.Enabled = false;
        var retry = await client.IssueOkAsync(number);
        Assert.Equal("NGC-2026-000001", retry.GetProperty("policyNumber").GetString());
    }
}
