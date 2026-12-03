using System.Net;
using System.Text.Json;
using Northgate.Api.Tests.Infrastructure;

namespace Northgate.Api.Tests;

/// <summary>specs/quote-review scenarios over HTTP, plus "Unknown quote on review decision" from api-errors (task 5.1).</summary>
[Collection(PostgresCollection.Name)]
public class QuoteReviewTests(PostgresFixture postgres)
{
    private async Task<ApiFactory> StartAsync(string? database = null, Dictionary<string, string?>? config = null)
    {
        var factory = new ApiFactory(database ?? await postgres.CreateDatabaseAsync(), config);
        factory.SetToday(2026, 12, 1);
        return factory;
    }

    private static string[] ReasonCodes(JsonElement quote) =>
        quote.GetProperty("reviewReasons").EnumerateArray().Select(r => r.GetProperty("code").GetString()!).ToArray();

    // ---- Review rule evaluation (HTTP) ----

    [Fact]
    public async Task Above_the_general_threshold()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(businessType: "Office", insuredValue: 1_000_000.01m);

        var quote = await response.ReadJsonAsync();
        Assert.Equal("PendingReview", quote.GetProperty("status").GetString());
        Assert.True(quote.GetProperty("reviewRequired").GetBoolean());
        Assert.Equal(new[] { "HIGH_INSURED_VALUE" }, ReasonCodes(quote));
        Assert.Equal(1_320.00m, quote.GetProperty("annualPremium").GetDecimal());
    }

    [Fact]
    public async Task At_the_general_threshold_no_review()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var quote = await (await client.CreateQuoteAsync(businessType: "Office", insuredValue: 1_000_000.00m)).ReadJsonAsync();

        Assert.Equal("Open", quote.GetProperty("status").GetString());
        Assert.False(quote.GetProperty("reviewRequired").GetBoolean());
        Assert.Empty(ReasonCodes(quote));
    }

    [Fact]
    public async Task Hazardous_trade_above_its_threshold()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var quote = await (await client.CreateQuoteAsync(businessType: "Restaurant", insuredValue: 750_000.01m)).ReadJsonAsync();

        Assert.Equal("PendingReview", quote.GetProperty("status").GetString());
        Assert.Equal(new[] { "HIGH_HAZARD_TRADE" }, ReasonCodes(quote));
        Assert.Equal(2_805.00m, quote.GetProperty("annualPremium").GetDecimal());
    }

    [Fact]
    public async Task Both_reasons()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var quote = await (await client.CreateQuoteAsync(businessType: "Workshop", insuredValue: 1_500_000.00m)).ReadJsonAsync();

        Assert.Equal("PendingReview", quote.GetProperty("status").GetString());
        Assert.Equal(new[] { "HIGH_INSURED_VALUE", "HIGH_HAZARD_TRADE" }, ReasonCodes(quote));
        Assert.Equal(7_425.00m, quote.GetProperty("annualPremium").GetDecimal());
    }

    // ---- Review visible to the agent ----

    [Fact]
    public async Task General_threshold_message()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync(businessType: "Office", insuredValue: 1_000_000.01m);

        var reason = Assert.Single((await client.GetQuoteAsync(number)).GetProperty("reviewReasons").EnumerateArray());

        Assert.Equal("HIGH_INSURED_VALUE", reason.GetProperty("code").GetString());
        Assert.Equal("Insured values above 1,000,000.00 require review.", reason.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Hazardous_trade_message()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync(businessType: "Restaurant", insuredValue: 750_000.01m);

        var reason = Assert.Single((await client.GetQuoteAsync(number)).GetProperty("reviewReasons").EnumerateArray());

        Assert.Equal("HIGH_HAZARD_TRADE", reason.GetProperty("code").GetString());
        Assert.Equal("Restaurant quotes above 750,000.00 require review (hazardous trade).", reason.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Message_keeps_the_threshold_applied_at_creation()
    {
        var database = await postgres.CreateDatabaseAsync();
        string number;
        await using (var original = await StartAsync(database))
        {
            using var client = original.CreateClient();
            number = await client.CreateQuoteOkAsync(businessType: "Office", insuredValue: 1_000_000.01m);
        }

        await using var changed = await StartAsync(database, new() { ["QuoteReview:GeneralThreshold"] = "800000.00" });
        using var changedClient = changed.CreateClient();
        var reason = Assert.Single((await changedClient.GetQuoteAsync(number)).GetProperty("reviewReasons").EnumerateArray());

        Assert.Equal("Insured values above 1,000,000.00 require review.", reason.GetProperty("message").GetString());
    }

    // ---- Approve or reject ----

    private static async Task<string> PendingQuoteAsync(HttpClient client, string agent = "ana") =>
        await client.CreateQuoteOkAsync(agent, businessType: "Office", insuredValue: 1_500_000.00m);

    [Fact]
    public async Task Approval_by_a_second_agent()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await PendingQuoteAsync(client, "ana");

        var response = await client.DecideAsync(number, "approve", "luis", "Sprinklers verified on site");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var quote = await response.ReadJsonAsync();
        Assert.Equal("Open", quote.GetProperty("status").GetString());
        var decision = quote.GetProperty("reviewDecision");
        Assert.Equal("Approved", decision.GetProperty("outcome").GetString());
        Assert.Equal("luis", decision.GetProperty("decidedBy").GetString());
        Assert.Equal("Sprinklers verified on site", decision.GetProperty("reason").GetString());
        Assert.Equal(factory.Time.GetUtcNow(), decision.GetProperty("decidedAt").GetDateTimeOffset());
        Assert.Equal("Open", (await client.GetQuoteAsync(number)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Rejection()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await PendingQuoteAsync(client);

        var response = await client.DecideAsync(number, "reject", "luis", "No fire inspection certificate");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Rejected", (await response.ReadJsonAsync()).GetProperty("status").GetString());
        Assert.Equal("Rejected", (await client.GetQuoteAsync(number)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Approval_keeps_the_original_validity()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await PendingQuoteAsync(client);

        factory.SetToday(2026, 12, 20);
        var response = await client.DecideAsync(number, "approve", "luis", "Sprinklers verified on site");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("2026-12-31", (await response.ReadJsonAsync()).GetProperty("validUntil").GetString());
    }

    [Fact]
    public async Task Missing_reason()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await PendingQuoteAsync(client);

        var response = await client.DecideAsync(number, "approve", "luis", "");

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.NotEmpty(problem.FieldErrorCodes("reason"));
    }

    [Fact]
    public async Task Concurrent_decisions()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await PendingQuoteAsync(client, "ana");

        var responses = await Task.WhenAll(
            client.DecideAsync(number, "approve", "luis", "Sprinklers verified on site"),
            client.DecideAsync(number, "approve", "marta", "Sprinklers verified on site"));

        var winners = responses.Where(r => r.StatusCode == HttpStatusCode.OK).ToArray();
        var losers = responses.Where(r => r.StatusCode != HttpStatusCode.OK).ToArray();
        Assert.Single(winners);
        var loser = Assert.Single(losers);
        var problem = await loser.ReadJsonAsync();
        var code = problem.GetProperty("code").GetString();
        Assert.True(
            (loser.StatusCode == HttpStatusCode.Conflict && code == "CONFLICT")
            || ((int)loser.StatusCode == 422 && code == "QUOTE_NOT_PENDING_REVIEW"),
            $"Unexpected loser response {(int)loser.StatusCode} {code}.");

        var decidedBy = (await winners[0].ReadJsonAsync()).GetProperty("reviewDecision").GetProperty("decidedBy").GetString();
        var stored = await client.GetQuoteAsync(number);
        Assert.Equal("Open", stored.GetProperty("status").GetString());
        Assert.Equal(decidedBy, stored.GetProperty("reviewDecision").GetProperty("decidedBy").GetString());
    }

    // ---- Four-eyes ----

    [Fact]
    public async Task Creator_tries_to_approve()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await PendingQuoteAsync(client, "ana");

        var response = await client.DecideAsync(number, "approve", "ana", "Looks fine to me");

        await response.AssertProblemAsync(422, "SELF_APPROVAL_NOT_ALLOWED");
        Assert.Equal("PendingReview", (await client.GetQuoteAsync(number)).GetProperty("status").GetString());
    }

    // ---- Decision only on quotes pending review ----

    [Fact]
    public async Task Quote_without_review()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync("ana");

        var response = await client.DecideAsync(number, "approve", "luis", "Not needed really");

        await response.AssertProblemAsync(422, "QUOTE_NOT_PENDING_REVIEW");
    }

    [Fact]
    public async Task Expired_quote()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync("ana");
        factory.SetToday(2027, 1, 1);

        var response = await client.DecideAsync(number, "approve", "luis", "Too late now");

        await response.AssertProblemAsync(422, "QUOTE_EXPIRED");
    }

    // ---- api-errors ----

    [Fact]
    public async Task Unknown_quote_on_review_decision()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.DecideAsync("Q-2026-999999", "approve", "luis", "Sprinklers verified on site");

        await response.AssertProblemAsync(404, "NOT_FOUND");
    }

    // ---- Configurable review rule ----

    [Fact]
    public async Task Lower_general_threshold_applies_to_new_quotes()
    {
        await using var factory = await StartAsync(config: new() { ["QuoteReview:GeneralThreshold"] = "800000.00" });
        using var client = factory.CreateClient();

        var quote = await (await client.CreateQuoteAsync(businessType: "Office", insuredValue: 900_000.00m)).ReadJsonAsync();

        Assert.Equal("PendingReview", quote.GetProperty("status").GetString());
        Assert.Equal(new[] { "HIGH_INSURED_VALUE" }, ReasonCodes(quote));
    }

    [Fact]
    public async Task Existing_quotes_are_not_re_evaluated()
    {
        var database = await postgres.CreateDatabaseAsync();
        string number;
        await using (var original = await StartAsync(database))
        {
            using var client = original.CreateClient();
            number = await client.CreateQuoteOkAsync(businessType: "Office", insuredValue: 900_000.00m);
            Assert.Equal("Open", (await client.GetQuoteAsync(number)).GetProperty("status").GetString());
        }

        await using var changed = await StartAsync(database, new() { ["QuoteReview:GeneralThreshold"] = "800000.00" });
        using var changedClient = changed.CreateClient();

        Assert.Equal("Open", (await changedClient.GetQuoteAsync(number)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Creator_with_a_different_case()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await PendingQuoteAsync(client, "ana");

        var response = await client.DecideAsync(number, "approve", " Ana ", "Looks fine to me");

        await response.AssertProblemAsync(422, "SELF_APPROVAL_NOT_ALLOWED");
        Assert.Equal("PendingReview", (await client.GetQuoteAsync(number)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Creator_decides_an_expired_quote()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await PendingQuoteAsync(client, "ana");
        factory.SetToday(2027, 1, 1);

        var response = await client.DecideAsync(number, "approve", "ana", "Too late now");

        await response.AssertProblemAsync(422, "QUOTE_EXPIRED");
    }
}
