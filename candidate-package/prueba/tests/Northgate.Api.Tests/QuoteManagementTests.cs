using System.Net;
using Northgate.Api.Tests.Infrastructure;

namespace Northgate.Api.Tests;

/// <summary>specs/quote-management scenarios over HTTP (task 5.1). Today is pinned with the fake clock.</summary>
[Collection(PostgresCollection.Name)]
public class QuoteManagementTests(PostgresFixture postgres)
{
    private async Task<ApiFactory> StartAsync(int year = 2026, int month = 12, int day = 1)
    {
        var factory = new ApiFactory(await postgres.CreateDatabaseAsync());
        factory.SetToday(year, month, day);
        return factory;
    }

    // ---- Create a quote ----

    [Fact]
    public async Task Quote_created_and_priced()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync("ana", "Blue Fern Café", "RetailShop", 200_000.00m, "2026-12-15");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.EndsWith("/api/quotes/Q-2026-000001", response.Headers.Location?.ToString());
        var quote = await response.ReadJsonAsync();
        Assert.Equal("Q-2026-000001", quote.GetProperty("quoteNumber").GetString());
        Assert.Equal(420.00m, quote.GetProperty("annualPremium").GetDecimal());
        Assert.Equal("2026-12-01", quote.GetProperty("createdOn").GetString());
        Assert.Equal("2026-12-31", quote.GetProperty("validUntil").GetString());
        Assert.Equal("Open", quote.GetProperty("status").GetString());
        Assert.Equal("ana", quote.GetProperty("createdBy").GetString());
        Assert.Equal("RetailShop", quote.GetProperty("businessType").GetString());
        Assert.Equal(200_000.00m, quote.GetProperty("insuredValue").GetDecimal());
        Assert.Equal("2026-12-15", quote.GetProperty("startDate").GetString());
    }

    [Fact]
    public async Task Sequential_numbering()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        Assert.Equal("Q-2026-000001", await client.CreateQuoteOkAsync());
        Assert.Equal("Q-2026-000002", await client.CreateQuoteOkAsync());
    }

    [Fact]
    public async Task Concurrent_creations_get_distinct_numbers()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        Assert.Equal("Q-2026-000001", await client.CreateQuoteOkAsync());

        var responses = await Task.WhenAll(client.CreateQuoteAsync(), client.CreateQuoteAsync());

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var numbers = (await Task.WhenAll(responses.Select(r => r.ReadJsonAsync())))
            .Select(q => q.GetProperty("quoteNumber").GetString()!).Order().ToArray();
        Assert.Equal(new[] { "Q-2026-000002", "Q-2026-000003" }, numbers);
    }

    [Fact]
    public async Task Numbering_restarts_with_the_creation_year()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        string last = "";
        for (var i = 0; i < 45; i++) last = await client.CreateQuoteOkAsync();
        Assert.Equal("Q-2026-000045", last);

        factory.SetToday(2027, 1, 1);
        var response = await client.CreateQuoteAsync(startDate: "2027-01-10");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Q-2027-000001", (await response.ReadJsonAsync()).GetProperty("quoteNumber").GetString());
    }

    // ---- Start date window ----

    [Fact]
    public async Task Start_date_today()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(startDate: "2026-12-01");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Start_date_60_days_ahead()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(startDate: "2027-01-30");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Start_date_61_days_ahead()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(startDate: "2027-01-31");

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.NotEmpty(problem.FieldErrorCodes("startDate"));
    }

    [Fact]
    public async Task Start_date_in_the_past()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(startDate: "2026-11-30");

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.NotEmpty(problem.FieldErrorCodes("startDate"));
    }

    // ---- Insured value range ----

    [Fact]
    public async Task Lower_bound_accepted()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(insuredValue: 10_000.00m);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Upper_bound_accepted()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(insuredValue: 2_000_000.00m);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Below_the_lower_bound()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(insuredValue: 9_999.99m);

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.NotEmpty(problem.FieldErrorCodes("insuredValue"));
    }

    [Fact]
    public async Task Above_the_upper_bound()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(insuredValue: 2_000_000.01m);

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.NotEmpty(problem.FieldErrorCodes("insuredValue"));
    }

    [Fact]
    public async Task More_than_2_decimals()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(insuredValue: 50_000.005m);

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.NotEmpty(problem.FieldErrorCodes("insuredValue"));
    }

    // ---- Business name and type validation ----

    [Fact]
    public async Task Name_trimmed()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(businessName: "  Blue Fern Café  ");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Blue Fern Café", (await response.ReadJsonAsync()).GetProperty("businessName").GetString());
    }

    [Fact]
    public async Task Name_at_the_maximum_length()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(businessName: new string('A', 200));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Name_too_short_after_trimming()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(businessName: " A ");

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.NotEmpty(problem.FieldErrorCodes("businessName"));
    }

    [Fact]
    public async Task Unknown_business_type()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(businessType: "Warehouse");

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.NotEmpty(problem.FieldErrorCodes("businessType"));
    }

    [Fact]
    public async Task Several_invalid_fields_reported_together()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(businessName: "", insuredValue: 5_000.00m);

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.NotEmpty(problem.FieldErrorCodes("businessName"));
        Assert.NotEmpty(problem.FieldErrorCodes("insuredValue"));
    }

    // ---- Quote validity ----

    [Fact]
    public async Task Last_valid_day()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync();

        factory.SetToday(2026, 12, 31);

        Assert.Equal("Open", (await client.GetQuoteAsync(number)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task First_expired_day()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync();

        factory.SetToday(2027, 1, 1);

        Assert.Equal("Expired", (await client.GetQuoteAsync(number)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Today_follows_the_Europe_Madrid_date_not_UTC()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync();

        factory.Time.SetUtcNow(new DateTimeOffset(2026, 12, 31, 23, 30, 0, TimeSpan.Zero));

        Assert.Equal("Expired", (await client.GetQuoteAsync(number)).GetProperty("status").GetString());
    }

    // ---- Quote status ----

    [Fact]
    public async Task Pending_review_quote_that_expires()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync(businessType: "Office", insuredValue: 1_500_000.00m);
        Assert.Equal("PendingReview", (await client.GetQuoteAsync(number)).GetProperty("status").GetString());

        factory.SetToday(2027, 1, 1);

        Assert.Equal("Expired", (await client.GetQuoteAsync(number)).GetProperty("status").GetString());
    }

    // ---- Read and list ----

    [Fact]
    public async Task Read_an_existing_quote()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        var number = await client.CreateQuoteOkAsync();

        var response = await client.GetAsync($"/api/quotes/{number}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var quote = await response.ReadJsonAsync();
        Assert.Equal("Q-2026-000001", quote.GetProperty("quoteNumber").GetString());
        Assert.Equal("Open", quote.GetProperty("status").GetString());
        Assert.Equal("Blue Fern Café", quote.GetProperty("businessName").GetString());
    }

    [Fact]
    public async Task Unknown_quote()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/quotes/Q-2026-999999");

        await response.AssertProblemAsync(404, "NOT_FOUND");
    }

    [Fact]
    public async Task List_quotes_pending_review()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();
        await client.CreateQuoteOkAsync();
        var pending = await client.CreateQuoteOkAsync(businessType: "Office", insuredValue: 1_500_000.00m);
        await client.CreateQuoteOkAsync();

        var response = await client.GetAsync("/api/quotes?status=PendingReview");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.ReadJsonAsync();
        Assert.Equal(1, page.GetProperty("totalCount").GetInt32());
        var item = Assert.Single(page.GetProperty("items").EnumerateArray());
        Assert.Equal(pending, item.GetProperty("quoteNumber").GetString());
    }
}
