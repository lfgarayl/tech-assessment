using Northgate.Api.Tests.Infrastructure;

namespace Northgate.Api.Tests;

/// <summary>specs/api-errors "Field error code per validation rule" scenarios that use the quote form, on the real endpoint.</summary>
[Collection(PostgresCollection.Name)]
public class QuoteFieldErrorTests(PostgresFixture postgres)
{
    private async Task<ApiFactory> StartAsync()
    {
        var factory = new ApiFactory(await postgres.CreateDatabaseAsync());
        factory.SetToday(2026, 12, 1);
        return factory;
    }

    [Fact]
    public async Task Missing_field_businessName_is_REQUIRED()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(businessName: QuoteApi.Omit);

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.Contains("REQUIRED", problem.FieldErrorCodes("businessName"));
    }

    [Fact]
    public async Task Start_date_outside_the_window_is_OUT_OF_RANGE()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(startDate: "2027-01-31");

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.Contains("OUT_OF_RANGE", problem.FieldErrorCodes("startDate"));
    }

    [Fact]
    public async Task Too_many_decimals_is_INVALID_FORMAT()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(insuredValue: 50_000.005m);

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.Contains("INVALID_FORMAT", problem.FieldErrorCodes("insuredValue"));
    }

    [Fact]
    public async Task Unknown_business_type_is_a_field_error_INVALID_VALUE()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(businessType: "Warehouse");

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.Contains("INVALID_VALUE", problem.FieldErrorCodes("businessType"));
    }

    [Fact]
    public async Task Unparseable_date_on_the_quote_endpoint_is_INVALID_FORMAT()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(startDate: "15/12/2026");

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.Contains("INVALID_FORMAT", problem.FieldErrorCodes("startDate"));
    }

    [Fact]
    public async Task Name_too_short_and_too_long()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var tooShort = await (await client.CreateQuoteAsync(businessName: " A ")).AssertProblemAsync(400, "VALIDATION_FAILED");
        var tooLong = await (await client.CreateQuoteAsync(businessName: new string('A', 201))).AssertProblemAsync(400, "VALIDATION_FAILED");

        Assert.Contains("TOO_SHORT", tooShort.FieldErrorCodes("businessName"));
        Assert.Contains("TOO_LONG", tooLong.FieldErrorCodes("businessName"));
    }

    [Fact]
    public async Task Missing_insured_value_is_REQUIRED()
    {
        await using var factory = await StartAsync();
        using var client = factory.CreateClient();

        var response = await client.CreateQuoteAsync(insuredValue: QuoteApi.Omit);

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.Contains("REQUIRED", problem.FieldErrorCodes("insuredValue"));
    }
}
