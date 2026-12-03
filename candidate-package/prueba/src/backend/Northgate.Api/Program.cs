using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.EntityFrameworkCore;
using Northgate.Api.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddJsonConsole(o =>
{
    o.IncludeScopes = true;
    o.UseUtcTimestamp = true;
    o.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
});

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<BusinessClock>();

// No retrying execution strategy (D2). The connection string is read lazily so test hosts can override it.
builder.Services.AddDbContext<NorthgateDbContext>((sp, options) =>
    options.UseNpgsql(sp.GetRequiredService<IConfiguration>().GetConnectionString("Northgate")));

builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);
builder.Services.Configure<JsonOptions>(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks().AddDbContextCheck<NorthgateDbContext>(tags: ["ready"]);

var app = builder.Build();

// Startup checks: the Europe/Madrid zone must resolve; migrations are applied before serving.
_ = app.Services.GetRequiredService<BusinessClock>();
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<NorthgateDbContext>().Database.Migrate();
}

// Pipeline order (D13):
// 1. RequestLoggingMiddleware (task group 3)
// 2. exception handler (framework default for now; custom IExceptionHandler in task group 3)
app.UseExceptionHandler();
// 3. UseStatusCodePages (task group 3)
// 4. routing and endpoints (agent and validation filters in task group 3)
app.MapHealthChecks("/health/live", new() { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new() { Predicate = r => r.Tags.Contains("ready") });

app.Run();

public partial class Program;
