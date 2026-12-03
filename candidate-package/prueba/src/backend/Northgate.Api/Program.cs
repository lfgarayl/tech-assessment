using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Northgate.Api.Common;
using Northgate.Api.Infrastructure;
using Northgate.Api.Policies;
using Northgate.Api.Quotes;
using Northgate.Api.Reference;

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
    options.UseNpgsql(sp.GetRequiredService<IConfiguration>().GetConnectionString("Northgate"))
        .AddInterceptors(sp.GetServices<IInterceptor>()));

builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);
builder.Services.Configure<JsonOptions>(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddQuotes();
builder.Services.AddPolicies();
builder.Services.AddHealthChecks().AddDbContextCheck<NorthgateDbContext>(tags: ["ready"]);

var app = builder.Build();

// Startup checks: the Europe/Madrid zone must resolve; migrations are applied before serving.
_ = app.Services.GetRequiredService<BusinessClock>();
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<NorthgateDbContext>().Database.Migrate();
}
await DemoSeed.RunAsync(app.Services);

// Pipeline order (D13): request logging, exception handler, status code pages, routing and endpoints.
// The framework answers a wrong content type with an empty 415; the spec maps it to 400 VALIDATION_FAILED.
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages(context => context.HttpContext.Response.StatusCode switch
{
    StatusCodes.Status404NotFound => ProblemDetailsWriter.WriteAsync(context.HttpContext, 404, "NOT_FOUND", "Not found", "The requested resource was not found."),
    StatusCodes.Status405MethodNotAllowed => ProblemDetailsWriter.WriteAsync(context.HttpContext, 405, "METHOD_NOT_ALLOWED", "Method not allowed", "The HTTP method is not allowed for this resource."),
    StatusCodes.Status415UnsupportedMediaType => ProblemDetailsWriter.WriteValidationAsync(context.HttpContext, null, "The request content type must be application/json."),
    _ => Task.CompletedTask,
});
app.MapReference();
app.MapQuotes();
app.MapPolicies();
app.MapHealthChecks("/health/live", new() { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new() { Predicate = r => r.Tags.Contains("ready") });

app.Run();

public partial class Program;
