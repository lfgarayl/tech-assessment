using System.Net;
using System.Text.Json;
using Northgate.Api.Tests.Infrastructure;
using Npgsql;

namespace Northgate.Api.Tests;

/// <summary>Task 8.3: demo seed loaded at startup when Seed:Enabled is true and the database is empty.</summary>
[Collection(PostgresCollection.Name)]
public class DemoSeedTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly Dictionary<string, string?> SeedOn = new() { ["Seed:Enabled"] = "true" };

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() { NpgsqlConnection.ClearAllPools(); return Task.CompletedTask; }

    private static async Task<JsonElement> GetAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    [Fact]
    public async Task Demo_seed_shows_Active_Cancelled_and_Expired_policies_and_a_pending_review_quote()
    {
        await using var factory = new ApiFactory(await postgres.CreateDatabaseAsync(), SeedOn);
        using var client = factory.CreateClient();

        var policies = await GetAsync(client, "/api/policies?pageSize=50");
        var statuses = policies.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("status").GetString()).ToHashSet();
        Assert.Contains("Active", statuses);
        Assert.Contains("Cancelled", statuses);
        Assert.Contains("Expired", statuses);

        var pending = await GetAsync(client, "/api/quotes?status=PendingReview");
        Assert.Equal(1, pending.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Demo_seed_is_not_loaded_twice()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        int policies, quotes;
        await using (var first = new ApiFactory(connectionString, SeedOn))
        {
            using var client = first.CreateClient();
            policies = (await GetAsync(client, "/api/policies")).GetProperty("totalCount").GetInt32();
            quotes = (await GetAsync(client, "/api/quotes")).GetProperty("totalCount").GetInt32();
        }
        Assert.True(policies > 0);

        await using var second = new ApiFactory(connectionString, SeedOn);
        using var again = second.CreateClient();
        Assert.Equal(policies, (await GetAsync(again, "/api/policies")).GetProperty("totalCount").GetInt32());
        Assert.Equal(quotes, (await GetAsync(again, "/api/quotes")).GetProperty("totalCount").GetInt32());
    }
}
