namespace Northgate.Api.Common;

public static class AgentExtensions
{
    /// <summary>The acting agent from X-Agent-Name. Call only on endpoints that use <c>RequireAgent</c>.</summary>
    public static string GetAgent(this HttpContext context) =>
        context.Request.Headers[EndpointFilterExtensions.AgentHeader].ToString().Trim();
}
