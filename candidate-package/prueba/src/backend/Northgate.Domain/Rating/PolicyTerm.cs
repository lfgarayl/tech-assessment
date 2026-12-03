namespace Northgate.Domain.Rating;

public readonly record struct PolicyTerm(DateOnly Start, DateOnly End)
{
    public static PolicyTerm FromStart(DateOnly start)
    {
        var end = start.Month == 2 && start.Day == 29
            ? new DateOnly(start.Year + 1, 2, 28)
            : start.AddYears(1).AddDays(-1);
        return new PolicyTerm(start, end);
    }

    public int Days => End.DayNumber - Start.DayNumber + 1;

    public bool Contains(DateOnly date) => Start <= date && date <= End;

    public int DaysRemaining(DateOnly effectiveDate) => End.DayNumber - effectiveDate.DayNumber + 1;
}
