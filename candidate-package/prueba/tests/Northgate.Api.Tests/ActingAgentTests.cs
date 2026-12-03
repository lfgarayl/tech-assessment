using System.Net;
using Northgate.Api.Tests.Infrastructure;
using static Northgate.Api.Tests.Infrastructure.TestEndpointsStartupFilter;

namespace Northgate.Api.Tests;

/// <summary>premium-ledger "Acting agent on every write" and the order of 400 checks (design D3), via test-only endpoints.</summary>
[Collection(PostgresCollection.Name)]
public class ActingAgentTests(PostgresFixture postgres)
{
    private async Task<(ApiFactory Factory, HttpClient Client)> StartAsync()
    {
        var factory = new ApiFactory(await postgres.CreateDatabaseAsync());
        return (factory, factory.CreateClient());
    }

    [Fact]
    public async Task Missing_header_on_a_write_is_400_AGENT_REQUIRED()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.PostJsonAsync(QuotesPath, HttpTestHelpers.ValidQuoteJson, agent: null);

        await response.AssertProblemAsync(400, "AGENT_REQUIRED");
    }

    [Fact]
    public async Task Blank_header_on_a_write_is_400_AGENT_REQUIRED()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.PostJsonAsync(QuotesPath, HttpTestHelpers.ValidQuoteJson, agent: "   ");

        await response.AssertProblemAsync(400, "AGENT_REQUIRED");
    }

    [Fact]
    public async Task Read_requests_do_not_need_it()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.GetAsync("/test-only/read");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Order_of_400_checks_malformed_body_without_header_is_VALIDATION_FAILED()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.PostJsonAsync(QuotesPath, "{ not json", agent: null);

        await response.AssertProblemAsync(400, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task Order_of_400_checks_valid_body_without_header_is_AGENT_REQUIRED()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.PostJsonAsync(QuotesPath, HttpTestHelpers.ValidQuoteJson, agent: null);

        await response.AssertProblemAsync(400, "AGENT_REQUIRED");
    }

    [Fact]
    public async Task Order_of_400_checks_invalid_body_without_header_is_AGENT_REQUIRED_before_field_validation()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.PostJsonAsync(QuotesPath, """{"businessName":"Café Central","insuredValue":5000.00,"startDate":"2026-07-01"}""", agent: null);

        await response.AssertProblemAsync(400, "AGENT_REQUIRED");
    }

    [Fact]
    public async Task Order_of_400_checks_header_present_and_invalid_body_is_VALIDATION_FAILED_with_field_errors()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.PostJsonAsync(QuotesPath, """{"businessName":"Café Central","insuredValue":5000.00,"startDate":"2026-07-01"}""");

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.Contains("OUT_OF_RANGE", problem.FieldErrorCodes("insuredValue"));
    }
}
