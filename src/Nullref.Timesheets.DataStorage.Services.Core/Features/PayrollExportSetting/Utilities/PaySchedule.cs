namespace Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollExportSetting.Utilities;

/// <summary>When clinicians are paid, worked out from the schedule the agency entered.</summary>
public static class PaySchedule
{
    /// <summary>The first pay date on or after <paramref name="today"/>, or null when there is no schedule (or a weekly or every-two-weeks one has no anchor date).</summary>
    public static DateOnly? Next(PayFrequencyConstants frequency, DateOnly? anchor, DateOnly today)
    {
        switch (frequency)
        {
            case PayFrequencyConstants.Weekly or PayFrequencyConstants.BiWeekly:
                if (anchor is null)
                    return null;

                var step = frequency == PayFrequencyConstants.Weekly ? 7 : 14;
                var ahead = anchor.Value.DayNumber - today.DayNumber;
                return today.AddDays(((ahead % step) + step) % step);

            case PayFrequencyConstants.SemiMonthly:
                var fifteenth = new DateOnly(today.Year, today.Month, 15);
                return today <= fifteenth ? fifteenth : new DateOnly(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month));

            default:
                return null;
        }
    }
}
