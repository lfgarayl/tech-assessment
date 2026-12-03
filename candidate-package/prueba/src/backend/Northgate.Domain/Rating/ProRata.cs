namespace Northgate.Domain.Rating;

public static class ProRata
{
    public static decimal Amount(decimal annualAmount, int daysRemaining, int termDays) =>
        Money.Round(annualAmount * daysRemaining / termDays);
}
