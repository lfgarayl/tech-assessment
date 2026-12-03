using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Northgate.Domain;
using Npgsql;

namespace Northgate.Api.Common;

/// <summary>Maps exceptions to Problem Details and logs them (design D3, D13).</summary>
public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public const string RouteItemKey = "Northgate.Route";
    public const string RouteValuesItemKey = "Northgate.RouteValues";

    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        // The exception handler middleware clears the endpoint; keep the route for the request log.
        var feature = context.Features.Get<IExceptionHandlerFeature>();
        if (feature is not null)
        {
            if (feature.Endpoint is RouteEndpoint re) context.Items[RouteItemKey] = re.RoutePattern.RawText;
            context.Items[RouteValuesItemKey] = feature.RouteValues;
        }

        switch (exception)
        {
            case BusinessRuleException ex:
                logger.LogInformation("Business rule rejected the request with {Code}", ex.Code);
                await ProblemDetailsWriter.WriteAsync(context, StatusCodes.Status422UnprocessableEntity, ex.Code, "Business rule violated", ex.Detail);
                break;
            case NotFoundException ex:
                await ProblemDetailsWriter.WriteAsync(context, StatusCodes.Status404NotFound, "NOT_FOUND", "Not found", ex.Detail);
                break;
            case BadHttpRequestException ex:
                await WriteBadRequestAsync(context, ex);
                break;
            case DbUpdateConcurrencyException:
            case DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } }:
                logger.LogInformation("Conflicting change rejected with {Code}", "CONFLICT");
                await ProblemDetailsWriter.WriteAsync(context, StatusCodes.Status409Conflict, "CONFLICT", "Conflict",
                    "The resource was changed by another request. Reload and try again.");
                break;
            default:
                logger.LogError(exception, "Unexpected error");
                await ProblemDetailsWriter.WriteAsync(context, StatusCodes.Status500InternalServerError, "INTERNAL_ERROR", "Internal error",
                    "An unexpected error occurred.");
                break;
        }
        return true;
    }

    private static Task WriteBadRequestAsync(HttpContext context, BadHttpRequestException ex)
    {
        if (ex.InnerException is JsonException { Path: { Length: > 2 } path } && path.StartsWith("$."))
        {
            var field = path[2..];
            return ProblemDetailsWriter.WriteValidationAsync(context, new Dictionary<string, FieldError[]>
            {
                [field] = [new FieldError("INVALID_FORMAT", $"The value of '{field}' has an invalid format.")],
            });
        }
        return ProblemDetailsWriter.WriteValidationAsync(context, null, "The request body is missing, not valid JSON, or has the wrong content type.");
    }
}
