using System.Net;
using Northgate.Api.Tests.Infrastructure;

namespace Northgate.Api.Tests;

[Collection(PostgresCollection.Name)]
public class ReferenceDataTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Current_rule_readable_reference_data_has_thresholds_and_hazardous_trades()
    {
        await using var factory = new ApiFactory(await postgres.CreateDatabaseAsync());
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/reference");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rule = (await response.ReadJsonAsync()).GetProperty("quoteReviewRule");
        Assert.Equal(1_000_000.00m, rule.GetProperty("generalThreshold").GetDecimal());
        Assert.Equal(new[] { "Restaurant", "Workshop" }, rule.GetProperty("hazardousTrades").EnumerateArray().Select(e => e.GetString()!).Order().ToArray());
        Assert.Equal(750_000.00m, rule.GetProperty("hazardousThreshold").GetDecimal());
    }
}
