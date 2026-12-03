using System.Net;
using System.Text.Json;
using Northgate.Api.Tests.Infrastructure;
using Npgsql;

namespace Northgate.Api.Tests;

/// <summary>
/// specs/policy-search (text query, status filter, pagination, result fields) and the api-errors scenarios
/// "Malformed number in a query parameter" and "Page size too large" (task 8.1).
/// Policies are built through the real API with the fake clock (issued on 2026-12-10, term from 2026-12-15).
/// </summary>
[Collection(PostgresCollection.Name)]
public class PolicySearchTests(PostgresFixture postgres) : IAsyncLifetime
{
    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() { NpgsqlConnection.ClearAllPools(); return Task.CompletedTask; }

    private async Task<ApiFactory> StartAsync() => new ApiFactory(await postgres.CreateDatabaseAsync());

    private static async Task<string> IssueAsync(HttpClient client, string businessName = "Blue Fern Café")
    {
        var quote = await client.CreateQuoteOkAsync(businessName: businessName, startDate: "2026-12-15");
        return (await client.IssueOkAsync(quote)).GetProperty("policyNumber").GetString()!;
    }

    private static async Task IssueManyAsync(HttpClient client, int count)
    {
        for (var i = 0; i < count; i++) await IssueAsync(client, $"Shop {i + 1}");
    }

    private static async Task<JsonElement> SearchOkAsync(HttpClient client, string queryString = "")
    {
        var response = await client.GetAsync("/api/policies" + queryString);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    private static JsonElement[] Items(JsonElement page) => page.GetProperty("items").EnumerateArray().ToArray();

    private static string[] Names(JsonElement page) => Items(page).Select(i => i.GetProperty("businessName").GetString()!).ToArray();

    private static string[] Numbers(JsonElement page) => Items(page).Select(i => i.GetProperty("policyNumber").GetString()!).ToArray();

    private static string Q(string text) => "query=" + Uri.EscapeDataString(text);

    // ---- Search by number or business name ----

    [Fact]
    public async Task Search_Case_insensitive_with_accented_letters()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        factory.SetToday(2026, 12, 10);
        await IssueAsync(client, "Blue Fern Café");
        await IssueAsync(client, "Red Door Office");

        var page = await SearchOkAsync(client, "?" + Q("CAFÉ"));

        Assert.Equal(["Blue Fern Café"], Names(page));
    }

    [Fact]
    public async Task Search_Accents_are_significant()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        factory.SetToday(2026, 12, 10);
        await IssueAsync(client, "Blue Fern Café");

        var page = await SearchOkAsync(client, "?" + Q("cafe"));

        Assert.Empty(Items(page));
        Assert.Equal(0, page.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Search_Surrounding_spaces_are_ignored()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        factory.SetToday(2026, 12, 10);
        await IssueAsync(client, "Blue Fern Café");

        var page = await SearchOkAsync(client, "?" + Q("  café  "));

        Assert.Equal(["Blue Fern Café"], Names(page));
    }

    [Fact]
    public async Task Search_Business_name_substring()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        factory.SetToday(2026, 12, 10);
        await IssueAsync(client, "Blue Fern Café");
        await IssueAsync(client, "Bluebird Workshop");
        await IssueAsync(client, "Red Door Office");

        var page = await SearchOkAsync(client, "?" + Q("blue"));

        Assert.Equal(2, Items(page).Length);
        Assert.Equal(["Blue Fern Café", "Bluebird Workshop"], Names(page).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Search_Policy_number()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        factory.SetToday(2026, 12, 10);
        for (var i = 0; i < 3; i++) await IssueAsync(client, $"Shop {i + 1}");

        var page = await SearchOkAsync(client, "?" + Q("ngc-2026-000002"));

        Assert.Equal(["NGC-2026-000002"], Numbers(page));
    }

    [Fact]
    public async Task Search_No_match()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        factory.SetToday(2026, 12, 10);
        await IssueAsync(client);

        var page = await SearchOkAsync(client, "?" + Q("zzz"));

        Assert.Empty(Items(page));
        Assert.Equal(0, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, page.GetProperty("totalPages").GetInt32());
    }

    // ---- Filter by status ----

    [Fact]
    public async Task Filter_Cancelled_only()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        factory.SetToday(2026, 12, 10);
        for (var i = 0; i < 4; i++) await IssueAsync(client, $"Shop {i + 1}");
        factory.SetToday(2027, 6, 1);
        await client.CancelOkAsync("NGC-2026-000004", effectiveDate: "2027-06-15");

        var page = await SearchOkAsync(client, "?status=Cancelled");

        Assert.Equal(["NGC-2026-000004"], Numbers(page));
        Assert.Equal("Cancelled", Items(page)[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task Filter_Expired_is_evaluated_at_todays_date()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        factory.SetToday(2026, 12, 10);
        var number = await IssueAsync(client);
        factory.SetToday(2027, 12, 14);
        Assert.Empty(Items(await SearchOkAsync(client, "?status=Expired")));
        factory.SetToday(2027, 12, 15);

        var page = await SearchOkAsync(client, "?status=Expired");

        Assert.Equal([number], Numbers(page));
        Assert.Equal("Expired", Items(page)[0].GetProperty("status").GetString());
        Assert.Empty(Items(await SearchOkAsync(client, "?status=Active")));
    }

    [Fact]
    public async Task Filter_Query_and_filter_combined()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        factory.SetToday(2026, 12, 10);
        await IssueAsync(client, "Blue Fern Café");
        var bluebird = await IssueAsync(client, "Bluebird Workshop");
        factory.SetToday(2027, 6, 1);
        await client.CancelOkAsync(bluebird, effectiveDate: "2027-06-15");

        var page = await SearchOkAsync(client, "?" + Q("blue") + "&status=Active");

        Assert.Equal(["Blue Fern Café"], Names(page));
    }

    // ---- Pagination ----

    [Fact]
    public async Task Pagination_Last_partial_page()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        factory.SetToday(2026, 12, 10);
        await IssueManyAsync(client, 45);

        var page = await SearchOkAsync(client, "?page=3&pageSize=20");

        Assert.Equal(5, Items(page).Length);
        Assert.Equal(45, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(3, page.GetProperty("totalPages").GetInt32());
        Assert.Equal(3, page.GetProperty("page").GetInt32());
        Assert.Equal(20, page.GetProperty("pageSize").GetInt32());
    }

    [Fact]
    public async Task Pagination_Defaults()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        factory.SetToday(2026, 12, 10);
        await IssueManyAsync(client, 45);

        var page = await SearchOkAsync(client);

        Assert.Equal(1, page.GetProperty("page").GetInt32());
        Assert.Equal(20, page.GetProperty("pageSize").GetInt32());
        Assert.Equal(45, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(Enumerable.Range(26, 20).Reverse().Select(n => $"NGC-2026-{n:000000}"), Numbers(page));
    }

    [Fact]
    public async Task Pagination_Page_size_too_large()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/policies?pageSize=101");

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.Equal(["OUT_OF_RANGE"], problem.FieldErrorCodes("pageSize"));
    }

    [Fact]
    public async Task Pagination_Page_beyond_the_last()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        factory.SetToday(2026, 12, 10);
        await IssueManyAsync(client, 45);

        var page = await SearchOkAsync(client, "?page=4&pageSize=20");

        Assert.Empty(Items(page));
        Assert.Equal(45, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(3, page.GetProperty("totalPages").GetInt32());
    }

    // ---- Result fields ----

    [Fact]
    public async Task Result_fields_Result_row()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        factory.SetToday(2026, 12, 10);
        await IssueAsync(client, "Blue Fern Café");

        var row = Items(await SearchOkAsync(client)).Single();

        Assert.Equal("NGC-2026-000001", row.GetProperty("policyNumber").GetString());
        Assert.Equal("Blue Fern Café", row.GetProperty("businessName").GetString());
        Assert.Equal("RetailShop", row.GetProperty("businessType").GetString());
        Assert.Equal("Active", row.GetProperty("status").GetString());
        Assert.Equal("2026-12-15", row.GetProperty("termStart").GetString());
        Assert.Equal("2027-12-14", row.GetProperty("termEnd").GetString());
        Assert.Equal(200_000.00m, row.GetProperty("currentInsuredValue").GetDecimal());
        Assert.Equal(420.00m, row.GetProperty("premiumInForce").GetDecimal());
    }

    // ---- api-errors ----

    [Fact]
    public async Task Api_errors_Malformed_number_in_a_query_parameter()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/policies?page=abc");

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.Contains("INVALID_FORMAT", problem.FieldErrorCodes("page"));
    }

    [Fact]
    public async Task Api_errors_Page_size_too_large()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/policies?pageSize=101");

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.Contains("OUT_OF_RANGE", problem.FieldErrorCodes("pageSize"));
    }

    /// <summary>Contract: query maxLength 200; api-errors field code TOO_LONG (length after trimming).</summary>
    [Fact]
    public async Task Search_query_longer_than_200_characters_is_TOO_LONG()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var tooLong = await client.GetAsync("/api/policies?query=" + new string('a', 201));
        var atLimit = await client.GetAsync("/api/policies?query=" + Uri.EscapeDataString("  " + new string('a', 200) + "  "));

        var problem = await tooLong.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.Contains("TOO_LONG", problem.FieldErrorCodes("query"));
        Assert.Equal(System.Net.HttpStatusCode.OK, atLimit.StatusCode);
    }
}
