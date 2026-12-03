using System.Net;
using Northgate.Api.Tests.Infrastructure;
using Npgsql;

namespace Northgate.Api.Tests;

[Collection(PostgresCollection.Name)]
public class SmokeTests(PostgresFixture postgres)
{
    // Both tests do the same thing: they assert the database is fresh (migrated, no marker from another test)
    // and then dirty it. If databases were shared, whichever test ran second would fail.
    [Fact]
    public Task Test_database_is_isolated_and_empty_A() => AssertFreshDatabaseThenDirtyIt();

    [Fact]
    public Task Test_database_is_isolated_and_empty_B() => AssertFreshDatabaseThenDirtyIt();

    [Fact]
    public async Task Test_only_endpoint_failure_returns_problem_details_from_the_exception_handler()
    {
        await using var factory = new ApiFactory(await postgres.CreateDatabaseAsync());
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/test-only/throw");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Ready_health_check_returns_200_against_the_test_database()
    {
        await using var factory = new ApiFactory(await postgres.CreateDatabaseAsync());
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task AssertFreshDatabaseThenDirtyIt()
    {
        await using var connection = new NpgsqlConnection(await postgres.CreateDatabaseAsync());
        await connection.OpenAsync();

        await using var tables = new NpgsqlCommand(
            "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public'", connection);
        var names = new List<string>();
        await using (var reader = await tables.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync()) names.Add(reader.GetString(0));
        }

        Assert.Contains("__EFMigrationsHistory", names);
        Assert.DoesNotContain("isolation_marker", names);

        await using var dirty = new NpgsqlCommand("CREATE TABLE isolation_marker (id int)", connection);
        await dirty.ExecuteNonQueryAsync();
    }
}
