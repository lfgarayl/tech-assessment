using System.Net;
using System.Text.Json;

namespace Northgate.Api.Tests.Infrastructure;

/// <summary>Helpers for POST /api/policies/{n}/endorsements and /cancellation, and GET /api/policies/{n}.</summary>
public static class PolicyChangeApi
{
    /// <summary>An argument left null takes the valid default; <see cref="QuoteApi.Omit"/> removes the field.</summary>
    public static string EndorsementBody(object? newInsuredValue = null, object? effectiveDate = null, object? reason = null)
    {
        newInsuredValue ??= 300_000.00m; effectiveDate ??= "2027-06-15"; reason ??= "New stock";
        var body = new Dictionary<string, object?>();
        if (!ReferenceEquals(newInsuredValue, QuoteApi.Omit)) body["newInsuredValue"] = newInsuredValue;
        if (!ReferenceEquals(effectiveDate, QuoteApi.Omit)) body["effectiveDate"] = effectiveDate;
        if (!ReferenceEquals(reason, QuoteApi.Omit)) body["reason"] = reason;
        return JsonSerializer.Serialize(body);
    }

    public static string CancellationBody(object? effectiveDate = null, object? reason = null)
    {
        effectiveDate ??= "2027-06-15"; reason ??= "Business closed";
        var body = new Dictionary<string, object?>();
        if (!ReferenceEquals(effectiveDate, QuoteApi.Omit)) body["effectiveDate"] = effectiveDate;
        if (!ReferenceEquals(reason, QuoteApi.Omit)) body["reason"] = reason;
        return JsonSerializer.Serialize(body);
    }

    public static Task<HttpResponseMessage> EndorseAsync(this HttpClient client, string policyNumber, string? agent = "ana",
        object? newInsuredValue = null, object? effectiveDate = null, object? reason = null) =>
        client.PostJsonAsync($"/api/policies/{policyNumber}/endorsements", EndorsementBody(newInsuredValue, effectiveDate, reason), agent);

    public static Task<HttpResponseMessage> CancelAsync(this HttpClient client, string policyNumber, string? agent = "ana",
        object? effectiveDate = null, object? reason = null) =>
        client.PostJsonAsync($"/api/policies/{policyNumber}/cancellation", CancellationBody(effectiveDate, reason), agent);

    /// <summary>Endorses and asserts 200; returns the updated policy.</summary>
    public static async Task<JsonElement> EndorseOkAsync(this HttpClient client, string policyNumber, string agent = "ana",
        object? newInsuredValue = null, object? effectiveDate = null, object? reason = null)
    {
        var response = await client.EndorseAsync(policyNumber, agent, newInsuredValue, effectiveDate, reason);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    public static async Task<JsonElement> CancelOkAsync(this HttpClient client, string policyNumber, string agent = "ana",
        object? effectiveDate = null, object? reason = null)
    {
        var response = await client.CancelAsync(policyNumber, agent, effectiveDate, reason);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    public static async Task<JsonElement> GetPolicyAsync(this HttpClient client, string policyNumber)
    {
        var response = await client.GetAsync($"/api/policies/{policyNumber}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    public static JsonElement[] Movements(this JsonElement policy, string? type = null) =>
        policy.GetProperty("movements").EnumerateArray()
            .Where(m => type is null || m.GetProperty("type").GetString() == type).ToArray();

    public static JsonElement[] Versions(this JsonElement policy) => policy.GetProperty("versions").EnumerateArray().ToArray();

    public static JsonElement Version(this JsonElement policy, int number) =>
        policy.Versions().Single(v => v.GetProperty("versionNumber").GetInt32() == number);
}
