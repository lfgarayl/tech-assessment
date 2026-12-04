using System.Globalization;
using Microsoft.Extensions.Logging;
using Northgate.Api.Tests.Infrastructure;
using static Northgate.Api.Tests.Infrastructure.TestEndpointsStartupFilter;

namespace Northgate.Api.Tests;

/// <summary>api-errors "Requests and errors are logged" (design D13), via test-only endpoints.</summary>
[Collection(PostgresCollection.Name)]
public class RequestLoggingTests(PostgresFixture postgres)
{
    private async Task<(ApiFactory Factory, HttpClient Client)> StartAsync()
    {
        var factory = new ApiFactory(await postgres.CreateDatabaseAsync());
        return (factory, factory.CreateClient());
    }

    [Fact]
    public async Task Unexpected_error_is_logged_with_its_trace_id()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.PostJsonAsync("/test-only/explode", "{}");

        var problem = await response.AssertProblemAsync(500, "INTERNAL_ERROR");
        var traceId = problem.GetProperty("traceId").GetString();
        var errors = factory.Logs.GetSnapshot().Where(r => r.Level == LogLevel.Error).ToList();
        var entry = Assert.Single(errors);
        Assert.IsType<InvalidOperationException>(entry.Exception);
        Assert.Equal(traceId, entry.ScopeValues().GetValueOrDefault("TraceId"));
    }

    [Fact]
    public async Task One_entry_per_request_on_a_201_with_agent_location_duration_and_trace_id()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.PostJsonAsync(QuotesPath, HttpTestHelpers.ValidQuoteJson, agent: "ana");

        Assert.Equal(201, (int)response.StatusCode);
        var entry = Assert.Single(factory.Logs.RequestEntries());
        Assert.Equal("POST", entry.State("Method"));
        Assert.Equal(QuotesPath, "/" + entry.State("Route")!.TrimStart('/'));
        Assert.Equal("201", entry.State("StatusCode"));
        Assert.Equal(response.Headers.Location?.OriginalString, entry.State("Location"));
        Assert.True(double.TryParse(entry.State("ElapsedMs"), CultureInfo.InvariantCulture, out var elapsed) && elapsed >= 0);
        Assert.Null(entry.State("ErrorCode"));
        var scopes = entry.ScopeValues();
        Assert.Equal("ana", scopes.GetValueOrDefault("Agent"));
        Assert.True(HttpTestHelpers.IsHex32(scopes.GetValueOrDefault("TraceId")));
        // Each scope prints as readable text (the JSON console writes it as "Message"), never as a type name.
        Assert.Contains(entry.Scopes, s => s?.ToString() == "Agent:ana");
        Assert.DoesNotContain(entry.Scopes, s => s?.ToString()?.StartsWith("System.", StringComparison.Ordinal) == true);
    }

    [Fact]
    public async Task One_entry_per_request_without_agent_has_no_Agent_and_no_empty_scope()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.GetAsync("/api/reference");

        Assert.Equal(200, (int)response.StatusCode);
        var entry = Assert.Single(factory.Logs.RequestEntries());
        Assert.False(entry.ScopeValues().ContainsKey("Agent"));
        Assert.DoesNotContain(entry.Scopes, s => s is IEnumerable<KeyValuePair<string, object?>> pairs && !pairs.Any());
    }

    [Fact]
    public async Task One_entry_per_request_scope_TraceId_equals_the_response_traceId_on_an_error()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.PostJsonAsync("/test-only/quotes/Q-2026-000001/issue", "{}");

        var problem = await response.AssertProblemAsync(422, "QUOTE_EXPIRED");
        var entry = Assert.Single(factory.Logs.RequestEntries());
        Assert.Equal(problem.GetProperty("traceId").GetString(), entry.ScopeValues().GetValueOrDefault("TraceId"));
    }

    [Fact]
    public async Task Rejected_attempt_is_logged_with_422_error_code_agent_and_route_pattern()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        var response = await client.PostJsonAsync("/test-only/quotes/Q-2026-000001/issue", "{}", agent: "ana");

        await response.AssertProblemAsync(422, "QUOTE_EXPIRED");
        var entry = Assert.Single(factory.Logs.RequestEntries());
        Assert.Equal("422", entry.State("StatusCode"));
        Assert.Equal("QUOTE_EXPIRED", entry.State("ErrorCode"));
        Assert.Equal("ana", entry.ScopeValues().GetValueOrDefault("Agent"));
        // The exception handler clears the endpoint, so the route pattern must still be the pattern, not the path or "unmatched".
        Assert.Equal(IssuePattern, "/" + entry.State("Route")!.TrimStart('/'));
    }

    [Fact]
    public async Task Rejected_attempt_is_logged_on_the_real_issue_route()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;
        factory.SetToday(2026, 12, 1);
        var number = await client.CreateQuoteOkAsync("ana", startDate: "2026-12-15");
        factory.SetToday(2027, 1, 1);

        var response = await client.IssueAsync(number, "ana");

        await response.AssertProblemAsync(422, "QUOTE_EXPIRED");
        var entry = Assert.Single(factory.Logs.RequestEntries(), r => r.State("StatusCode") == "422");
        Assert.Equal("QUOTE_EXPIRED", entry.State("ErrorCode"));
        Assert.Equal("ana", entry.ScopeValues().GetValueOrDefault("Agent"));
    }

    [Fact]
    public async Task Bodies_are_not_logged_on_the_real_quote_route()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        factory.SetToday(2026, 12, 1);

        var response = await client.CreateQuoteAsync("ana", businessName: "Café Central");

        Assert.Equal(201, (int)response.StatusCode);
        Assert.NotEmpty(factory.Logs.RequestEntries()); // guards against a vacuous pass
        foreach (var record in factory.Logs.GetSnapshot())
        {
            var text = string.Join('\n',
                record.Message,
                record.Exception?.ToString(),
                record.State is IEnumerable<KeyValuePair<string, string?>> state ? string.Join(';', state.Select(p => $"{p.Key}={p.Value}")) : "",
                string.Join(';', record.ScopeValues().Select(p => $"{p.Key}={p.Value}")));
            Assert.DoesNotContain("Café Central", text);
            Assert.DoesNotContain("Caf\\u00E9", text);
        }
    }

    [Fact]
    public async Task Bodies_are_not_logged_on_success_or_on_failure()
    {
        var (factory, client) = await StartAsync();
        await using var _ = factory;

        await client.PostJsonAsync(QuotesPath, HttpTestHelpers.ValidQuoteJson);
        await client.PostJsonAsync(QuotesPath, """{"businessName":"Café Central","insuredValue":5000.00,"startDate":"2026-07-01"}""");
        await client.PostJsonAsync("/test-only/explode", """{"businessName":"Café Central"}""");

        var records = factory.Logs.GetSnapshot();
        Assert.Equal(3, factory.Logs.RequestEntries().Count); // guards against a vacuous pass: each request has its entry
        Assert.NotEmpty(records);
        foreach (var record in records)
        {
            var text = string.Join('\n',
                record.Message,
                record.Exception?.ToString(),
                record.State is IEnumerable<KeyValuePair<string, string?>> state ? string.Join(';', state.Select(p => $"{p.Key}={p.Value}")) : "",
                string.Join(';', record.ScopeValues().Select(p => $"{p.Key}={p.Value}")));
            Assert.DoesNotContain("Café Central", text);
            Assert.DoesNotContain("Caf\\u00E9", text);
        }
    }
}
