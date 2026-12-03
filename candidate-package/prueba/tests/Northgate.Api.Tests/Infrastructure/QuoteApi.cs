using System.Net;
using System.Text;
using System.Text.Json;

namespace Northgate.Api.Tests.Infrastructure;

/// <summary>Helpers for the quote endpoints (contract: POST /api/quotes, GET /api/quotes/{n}, POST .../approve|reject).</summary>
public static class QuoteApi
{
    /// <summary>Pins "today" (Europe/Madrid business date) by setting the fake UTC clock to 10:00Z that day.</summary>
    public static void SetToday(this ApiFactory factory, int year, int month, int day) =>
        factory.Time.SetUtcNow(new DateTimeOffset(year, month, day, 10, 0, 0, TimeSpan.Zero));

    /// <summary>Pass as an argument to leave a field out of the request body.</summary>
    public static readonly object Omit = new();

    /// <summary>Request body for POST /api/quotes. An argument left null takes the valid default; <see cref="Omit"/> removes the field.</summary>
    public static string QuoteBody(object? businessName = null, object? businessType = null,
        object? insuredValue = null, object? startDate = null)
    {
        businessName ??= "Blue Fern Café"; businessType ??= "RetailShop"; insuredValue ??= 200_000.00m; startDate ??= "2026-12-15";
        var body = new Dictionary<string, object?>();
        if (!ReferenceEquals(businessName, Omit)) body["businessName"] = businessName;
        if (!ReferenceEquals(businessType, Omit)) body["businessType"] = businessType;
        if (!ReferenceEquals(insuredValue, Omit)) body["insuredValue"] = insuredValue;
        if (!ReferenceEquals(startDate, Omit)) body["startDate"] = startDate;
        return JsonSerializer.Serialize(body);
    }

    public static Task<HttpResponseMessage> CreateQuoteAsync(this HttpClient client, string? agent = "ana", object? businessName = null,
        object? businessType = null, object? insuredValue = null, object? startDate = null) =>
        client.PostJsonAsync("/api/quotes", QuoteBody(businessName, businessType, insuredValue, startDate), agent);

    /// <summary>Creates a quote and asserts 201; returns the quote number.</summary>
    public static async Task<string> CreateQuoteOkAsync(this HttpClient client, string agent = "ana", object? businessName = null,
        object? businessType = null, object? insuredValue = null, object? startDate = null)
    {
        var response = await client.CreateQuoteAsync(agent, businessName, businessType, insuredValue, startDate);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadJsonAsync()).GetProperty("quoteNumber").GetString()!;
    }

    public static async Task<JsonElement> GetQuoteAsync(this HttpClient client, string quoteNumber)
    {
        var response = await client.GetAsync($"/api/quotes/{quoteNumber}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    public static Task<HttpResponseMessage> DecideAsync(this HttpClient client, string quoteNumber, string action, string? agent, string reason) =>
        client.PostJsonAsync($"/api/quotes/{quoteNumber}/{action}", JsonSerializer.Serialize(new { reason }), agent);
}
