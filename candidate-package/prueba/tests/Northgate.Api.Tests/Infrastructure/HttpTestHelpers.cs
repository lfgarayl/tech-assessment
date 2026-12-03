using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging.Testing;

namespace Northgate.Api.Tests.Infrastructure;

public static class HttpTestHelpers
{
    public const string ValidQuoteJson = """{"businessName":"Café Central","insuredValue":50000.00,"startDate":"2026-07-01"}""";

    public static Task<HttpResponseMessage> PostJsonAsync(this HttpClient client, string path, string json, string? agent = "ana", string mediaType = "application/json")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent(json, Encoding.UTF8, mediaType) };
        if (agent is not null) request.Headers.TryAddWithoutValidation("X-Agent-Name", agent);
        return client.SendAsync(request);
    }

    public static async Task<JsonElement> ReadJsonAsync(this HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(text);
        return doc.RootElement.Clone();
    }

    /// <summary>Asserts the response is Problem Details with all always-present members, and returns the body.</summary>
    public static async Task<JsonElement> AssertProblemAsync(this HttpResponseMessage response, int status, string code)
    {
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.ReadJsonAsync();
        foreach (var member in new[] { "type", "title", "status", "detail", "code", "traceId" })
            Assert.True(body.TryGetProperty(member, out _), $"Problem Details member '{member}' is missing.");
        Assert.Equal(status, body.GetProperty("status").GetInt32());
        Assert.Equal(code, body.GetProperty("code").GetString());
        Assert.Matches("^[0-9a-f]{32}$", body.GetProperty("traceId").GetString()!);
        return body;
    }

    public static string[] FieldErrorCodes(this JsonElement problem, string field)
    {
        Assert.True(problem.TryGetProperty("errors", out var errors), "Problem Details has no 'errors' member.");
        Assert.True(errors.TryGetProperty(field, out var list), $"errors has no entry for '{field}'.");
        return list.EnumerateArray().Select(e => e.GetProperty("code").GetString()!).ToArray();
    }

    /// <summary>All scope key/value pairs of a record, flattened (later scopes win).</summary>
    public static Dictionary<string, string?> ScopeValues(this FakeLogRecord record)
    {
        var values = new Dictionary<string, string?>();
        foreach (var scope in record.Scopes)
        {
            if (scope is IEnumerable<KeyValuePair<string, object?>> pairs)
                foreach (var (key, value) in pairs) values[key] = value?.ToString();
        }
        return values;
    }

    public static string? State(this FakeLogRecord record, string key) => record.GetStructuredStateValue(key);

    /// <summary>Request log entries: the structured entries that carry an elapsed time.</summary>
    public static List<FakeLogRecord> RequestEntries(this FakeLogCollector logs) =>
        logs.GetSnapshot().Where(r => r.StructuredStateKeys().Contains("ElapsedMs")).ToList();

    private static IEnumerable<string> StructuredStateKeys(this FakeLogRecord record) =>
        record.State is IEnumerable<KeyValuePair<string, string?>> pairs ? pairs.Select(p => p.Key) : [];

    public static bool IsHex32(string? value) => value is not null && Regex.IsMatch(value, "^[0-9a-f]{32}$");
}
