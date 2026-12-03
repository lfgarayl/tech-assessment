using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using Npgsql;

namespace Northgate.Api.Tests.Infrastructure;

/// <summary>API host in environment Testing over one test database, with a fake clock and captured logs.</summary>
public sealed class ApiFactory(string connectionString, IReadOnlyDictionary<string, string?>? extraConfiguration = null) : WebApplicationFactory<Program>
{
    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 6, 15, 10, 0, 0, TimeSpan.Zero));

    public FakeLogCollector Logs => Services.GetRequiredService<FakeLogCollector>();


    /// <summary>Releases the pooled connections of this factory's database so that many tests do not exhaust the server's connection limit.</summary>
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) ReleaseConnections();
    }

    private void ReleaseConnections()
    {
        using var connection = new NpgsqlConnection(connectionString);
        NpgsqlConnection.ClearPool(connection);
    }
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Northgate"] = connectionString,
            ["Seed:Enabled"] = "false",
        }).AddInMemoryCollection(extraConfiguration ?? new Dictionary<string, string?>()));
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<TimeProvider>(Time);
            services.AddLogging(logging => logging.AddFakeLogging());
            services.AddSingleton<IStartupFilter, TestEndpointsStartupFilter>();
            services.AddScoped<IValidator<TestQuoteRequest>, TestQuoteRequestValidator>();
        });
    }
}
