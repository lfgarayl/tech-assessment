namespace Northgate.Api.Infrastructure;

/// <summary>"Today" as the Europe/Madrid calendar date (ADR-004). Resolving the zone in the constructor makes a missing zone fail at startup.</summary>
public sealed class BusinessClock(TimeProvider timeProvider)
{
    private readonly TimeZoneInfo _zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), _zone).DateTime);
}
