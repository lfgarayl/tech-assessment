using System.Diagnostics;
using System.Globalization;

namespace Northgate.Api.Common;

/// <summary>Outermost middleware: one Information entry per request (design D13). Never logs bodies, queries or other headers.</summary>
public sealed class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger, TimeProvider time)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments("/health"))
        {
            await next(context);
            return;
        }

        var agent = context.Request.Headers[EndpointFilterExtensions.AgentHeader].ToString().Trim();
        if (agent.Length > EndpointFilterExtensions.AgentNameMaxLength) agent = agent[..EndpointFilterExtensions.AgentNameMaxLength];
        // A template scope prints as "Agent:ana" and carries the Agent property; a dictionary scope would print its
        // type name. Opened only when there is an agent, so reads without the header get no empty scope.
        using var _ = agent.Length > 0 ? logger.BeginScope("Agent:{Agent}", agent) : null;
        var start = time.GetTimestamp();
        try
        {
            await next(context);
        }
        finally
        {
            var elapsedMs = time.GetElapsedTime(start).TotalMilliseconds;
            var (route, routeValues) = ResolveRoute(context);
            var location = context.Response.StatusCode == StatusCodes.Status201Created
                ? context.Response.Headers.Location.ToString() : null;
            context.Items.TryGetValue(ProblemDetailsWriter.ErrorCodeItemKey, out var errorCode);

            logger.LogInformation("HTTP {Method} {Route} responded {StatusCode} in {ElapsedMs} ms {RouteValues} {Location} {ErrorCode}",
                context.Request.Method, route, context.Response.StatusCode,
                elapsedMs.ToString("0.###", CultureInfo.InvariantCulture), routeValues, location, errorCode);
        }
    }

    private static (string Route, string RouteValues) ResolveRoute(HttpContext context)
    {
        string? route = null;
        IEnumerable<KeyValuePair<string, object?>>? values = null;

        if (context.GetEndpoint() is RouteEndpoint endpoint)
        {
            route = endpoint.RoutePattern.RawText;
            values = context.Request.RouteValues;
        }
        else
        {
            route = context.Items[ApiExceptionHandler.RouteItemKey] as string;
            values = context.Items[ApiExceptionHandler.RouteValuesItemKey] as IEnumerable<KeyValuePair<string, object?>>;
        }

        return (route ?? "unmatched",
            string.Join(';', (values ?? []).Select(p => $"{p.Key}={Convert.ToString(p.Value, CultureInfo.InvariantCulture)}")));
    }
}
