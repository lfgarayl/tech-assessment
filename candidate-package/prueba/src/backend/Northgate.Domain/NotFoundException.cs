namespace Northgate.Domain;

/// <summary>An unknown resource, mapped to 404 NOT_FOUND. STUB: properties only.</summary>
public sealed class NotFoundException(string detail) : Exception(detail)
{
    public string Detail { get; } = detail;
}
