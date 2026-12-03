using System.Net;
using Northgate.Api.Tests.Infrastructure;
using static Northgate.Api.Tests.Infrastructure.TestEndpointsStartupFilter;

namespace Northgate.Api.Tests;

/// <summary>specs/api-errors scenarios, exercised through test-only endpoints (task 3.1).</summary>
[Collection(PostgresCollection.Name)]
public class ApiErrorFormatTests(PostgresFixture postgres)
{
    private async Task<(ApiFactory Factory, HttpClient Client)> StartAsync()
    {
        var factory = new ApiFactory(await postgres.CreateDatabaseAsync());
        return (factory, factory.CreateClient());
    }

    [Fact]
    public async Task Validation_error_shape_insured_value_out_of_range_is_400_with_field_error()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.PostJsonAsync(QuotesPath, """{"businessName":"Café Central","insuredValue":5000.00,"startDate":"2026-07-01"}""");

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.Contains("OUT_OF_RANGE", problem.FieldErrorCodes("insuredValue"));
        var message = problem.GetProperty("errors").GetProperty("insuredValue")[0].GetProperty("message").GetString();
        Assert.Contains("10,000.00", message);
        Assert.Contains("2,000,000.00", message);
    }

    [Fact]
    public async Task Business_rule_error_shape_is_422_with_code_and_detail_naming_the_date()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.PostJsonAsync("/test-only/quotes/Q-2026-000001/issue", "{}");

        var problem = await response.AssertProblemAsync(422, "QUOTE_EXPIRED");
        Assert.Contains("2026-05-01", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Unknown_route_is_404_problem_details_with_NOT_FOUND()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.GetAsync("/api/unknown");

        await response.AssertProblemAsync(404, "NOT_FOUND");
    }

    [Fact]
    public async Task Wrong_content_type_is_400_VALIDATION_FAILED()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.PostJsonAsync(QuotesPath, HttpTestHelpers.ValidQuoteJson, mediaType: "text/plain");

        await response.AssertProblemAsync(400, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task Malformed_JSON_is_400_VALIDATION_FAILED()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.PostJsonAsync(QuotesPath, "{ this is not json");

        await response.AssertProblemAsync(400, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task Unparseable_date_is_400_VALIDATION_FAILED_with_INVALID_FORMAT_on_startDate()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.PostJsonAsync(QuotesPath, """{"businessName":"Café Central","insuredValue":50000.00,"startDate":"15/12/2026"}""");

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.Contains("INVALID_FORMAT", problem.FieldErrorCodes("startDate"));
    }

    [Fact]
    public async Task Unexpected_error_hides_internals()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.PostJsonAsync("/test-only/explode", "{}");

        var problem = await response.AssertProblemAsync(500, "INTERNAL_ERROR");
        var raw = problem.GetRawText();
        Assert.DoesNotContain("secret internal message", raw);
        Assert.DoesNotContain("InvalidOperationException", raw);
        Assert.DoesNotMatch(@"\s{2,}at [\w.<>`]+\(", raw); // a stack frame: indented "at Namespace.Type.Method("
        Assert.DoesNotContain("stackTrace", raw, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Codes_are_stable_same_rule_twice_gives_same_code_and_different_detail()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var first = await client.PostJsonAsync("/test-only/quotes/Q-2026-000001/issue", "{}");
        var second = await client.PostJsonAsync("/test-only/quotes/Q-2026-000002/issue", "{}");

        var a = await first.AssertProblemAsync(422, "QUOTE_EXPIRED");
        var b = await second.AssertProblemAsync(422, "QUOTE_EXPIRED");
        Assert.NotEqual(a.GetProperty("detail").GetString(), b.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Known_route_with_unsupported_method_is_405_METHOD_NOT_ALLOWED()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.DeleteAsync("/api/quotes");

        await response.AssertProblemAsync(405, "METHOD_NOT_ALLOWED");
    }

    [Theory]
    [InlineData("pageSize=101", "pageSize", "OUT_OF_RANGE")]
    [InlineData("page=abc", "page", "INVALID_FORMAT")]
    [InlineData("status=Foo", "status", "INVALID_VALUE")]
    public async Task Quote_list_query_errors_are_400_VALIDATION_FAILED_with_field_code(string query, string field, string code)
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.GetAsync("/api/quotes?" + query);

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.Contains(code, problem.FieldErrorCodes(field));
    }

    [Fact]
    public async Task Agent_name_too_long_is_400_VALIDATION_FAILED_with_TOO_LONG_on_the_header()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.PostJsonAsync(QuotesPath, HttpTestHelpers.ValidQuoteJson, agent: new string('a', 101));

        var problem = await response.AssertProblemAsync(400, "VALIDATION_FAILED");
        Assert.Contains("TOO_LONG", problem.FieldErrorCodes("X-Agent-Name"));
    }
}
