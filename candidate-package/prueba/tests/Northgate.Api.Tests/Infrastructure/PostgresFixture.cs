using Microsoft.EntityFrameworkCore;
using Northgate.Api.Infrastructure;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Northgate.Api.Tests.Infrastructure;

/// <summary>One PostgreSQL container per test run. Migrations are applied once to a template database; each test copies it.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private const string TemplateName = "northgate_template";
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18")
        .WithCommand("-c", "max_connections=500") // every test has its own database and pool; the default of 100 is exhausted
        .Build();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        await ExecuteAsync($"CREATE DATABASE {TemplateName}");
        var options = new DbContextOptionsBuilder<NorthgateDbContext>()
            .UseNpgsql(ConnectionStringFor(TemplateName))
            .Options;
        await using (var db = new NorthgateDbContext(options))
        {
            await db.Database.MigrateAsync();
        }

        // PostgreSQL refuses to copy a template that has open connections.
        NpgsqlConnection.ClearAllPools();
    }

    public async Task DisposeAsync() => await _container.DisposeAsync();

    /// <summary>Creates a fresh database from the migrated template and returns its connection string.</summary>
    public async Task<string> CreateDatabaseAsync()
    {
        var name = $"test_{Guid.NewGuid():N}";
        await ExecuteAsync($"CREATE DATABASE {name} TEMPLATE {TemplateName}");
        return ConnectionStringFor(name);
    }

    private string ConnectionStringFor(string database) =>
        new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = database }.ConnectionString;

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_container.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Postgres";
}
