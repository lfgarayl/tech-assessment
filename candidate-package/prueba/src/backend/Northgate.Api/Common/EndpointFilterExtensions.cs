using FluentValidation;

namespace Northgate.Api.Common;

/// <summary>Endpoint opt-in for the cross-cutting filters. Register <c>RequireAgent</c> before <c>Validate</c>.</summary>
public static class EndpointFilterExtensions
{
    public const string AgentHeader = "X-Agent-Name";
    public const int AgentNameMaxLength = 100;

    /// <summary>Requires a valid X-Agent-Name header (AGENT_REQUIRED / TOO_LONG).</summary>
    public static RouteHandlerBuilder RequireAgent(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter(async (context, next) =>
        {
            var agent = context.HttpContext.Request.Headers[AgentHeader].ToString().Trim();
            if (agent.Length == 0)
            {
                await ProblemDetailsWriter.WriteAsync(context.HttpContext, StatusCodes.Status400BadRequest, "AGENT_REQUIRED",
                    "Agent required", $"The {AgentHeader} header is required.");
                return Results.Empty;
            }
            if (agent.Length > AgentNameMaxLength)
            {
                await ProblemDetailsWriter.WriteValidationAsync(context.HttpContext, new Dictionary<string, FieldError[]>
                {
                    [AgentHeader] = [new FieldError("TOO_LONG", $"The agent name must be at most {AgentNameMaxLength} characters.")],
                });
                return Results.Empty;
            }
            return await next(context);
        });

    /// <summary>Validates the <typeparamref name="TRequest"/> argument with its FluentValidation validator.</summary>
    public static RouteHandlerBuilder Validate<TRequest>(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter(async (context, next) =>
        {
            var request = context.Arguments.OfType<TRequest>().FirstOrDefault();
            if (request is not null)
            {
                var validator = context.HttpContext.RequestServices.GetRequiredService<IValidator<TRequest>>();
                var result = await validator.ValidateAsync(request, context.HttpContext.RequestAborted);
                if (!result.IsValid)
                {
                    var errors = result.Errors
                        .GroupBy(f => f.PropertyName)
                        .ToDictionary(g => g.Key, g => g.Select(f => new FieldError(f.ErrorCode, f.ErrorMessage)).ToArray());
                    await ProblemDetailsWriter.WriteValidationAsync(context.HttpContext, errors);
                    return Results.Empty;
                }
            }
            return await next(context);
        });
}
