using System.Text.Json;
using Npgsql;

namespace Northgate.Api.Tests.Infrastructure;

/// <summary>Helpers for POST /api/policies (issue) and raw SQL checks against the test database.</summary>
public static class PolicyApi
{
    public static Task<HttpResponseMessage> IssueAsync(this HttpClient client, string quoteNumber, string? agent = "luis") =>
        client.PostJsonAsync("/api/policies", JsonSerializer.Serialize(new { quoteNumber }), agent);

    /// <summary>Issues and asserts 201; returns the policy detail.</summary>
    public static async Task<JsonElement> IssueOkAsync(this HttpClient client, string quoteNumber, string agent = "luis")
    {
        var response = await client.IssueAsync(quoteNumber, agent);
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    /// <summary>Raw SQL checks do not pool: every test has its own database and the server has a connection limit.</summary>
    private static string Unpooled(string connectionString) =>
        new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString;

    public static async Task<T> ScalarAsync<T>(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(Unpooled(connectionString));
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync())!;
    }

    public static async Task<long> CountAsync(string connectionString, string table, string? where = null) =>
        await ScalarAsync<long>(connectionString, $"SELECT count(*) FROM \"{table}\"" + (where is null ? "" : $" WHERE {where}"));

    public static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(Unpooled(connectionString));
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
