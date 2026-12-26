namespace Nullref.Timesheets.Infrastructure;

/// <summary>
/// The one definition of how money is rounded (PLAN.md D8): USD, two decimal places, half away
/// from zero, applied at <b>line</b> level to the unrounded product and never to a total.
/// </summary>
public static class MoneyRounding
{
    public const int Decimals = 2;

    /// <summary>Rounds an unrounded amount to cents, half away from zero (12.625 -> 12.63, -12.625 -> -12.63).</summary>
    public static decimal Round(decimal amount)
        => Math.Round(amount, Decimals, MidpointRounding.AwayFromZero);

    /// <summary>Amount for <paramref name="minutes"/> at an hourly <paramref name="hourlyRate"/>, rounded at line level.</summary>
    public static decimal ForMinutes(int minutes, decimal hourlyRate)
        => Round(minutes * hourlyRate / 60m);

    /// <summary>Amount for <paramref name="units"/> at a flat <paramref name="unitRate"/>, rounded at line level.</summary>
    public static decimal ForUnits(decimal units, decimal unitRate)
        => Round(units * unitRate);
}
