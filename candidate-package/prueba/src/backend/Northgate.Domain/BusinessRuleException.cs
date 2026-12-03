namespace Northgate.Domain;

/// <summary>A business-rule violation, mapped to 422 with a stable <see cref="Code"/>. STUB: properties only.</summary>
public sealed class BusinessRuleException(string code, string detail) : Exception(detail)
{
    public string Code { get; } = code;

    public string Detail { get; } = detail;
}
