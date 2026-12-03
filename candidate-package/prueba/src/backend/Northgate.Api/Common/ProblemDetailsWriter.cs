using System.Diagnostics;

namespace Northgate.Api.Common;

public sealed record FieldError(string Code, string Message);

/// <summary>The single place that builds error responses (design D3) and records the code for the request log (D13).</summary>
public static class ProblemDetailsWriter
{
    public const string ErrorCodeItemKey = "Northgate.ErrorCode";

    public static Task WriteAsync(HttpContext context, int status, string code, string title, string detail,
        IReadOnlyDictionary<string, FieldError[]>? errors = null)
    {
        context.Items[ErrorCodeItemKey] = code;
        context.Response.StatusCode = status;

        var body = new Dictionary<string, object?>
        {
            ["type"] = $"https://northgate.example/errors/{code.ToLowerInvariant().Replace('_', '-')}", // kebab-case, as in the contract examples
            ["title"] = title,
            ["status"] = status,
            ["detail"] = detail,
            ["code"] = code,
            ["traceId"] = Activity.Current?.TraceId.ToHexString() ?? context.TraceIdentifier,
        };
        if (errors is not null) body["errors"] = errors;

        return context.Response.WriteAsJsonAsync(body, options: null, contentType: "application/problem+json");
    }

    public static Task WriteValidationAsync(HttpContext context, IReadOnlyDictionary<string, FieldError[]>? errors, string detail = "One or more fields are invalid.") =>
        WriteAsync(context, StatusCodes.Status400BadRequest, "VALIDATION_FAILED", "Validation failed", detail, errors);
}
