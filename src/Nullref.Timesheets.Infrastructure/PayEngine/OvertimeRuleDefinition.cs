namespace Nullref.Timesheets.Infrastructure.PayEngine;

/// <summary>Over what span the "regular hours" count toward period overtime.</summary>
public enum OvertimePeriod
{
    /// <summary>The timesheet week. Only <see cref="OvertimeRuleDefinition.WeeklyOtAfterMinutes"/> applies.</summary>
    Week = 0,

    /// <summary>A fixed 14-day period (two timesheet weeks), as in the hospital 8/80 arrangement.</summary>
    FourteenDays = 1,
}

/// <summary>
/// One overtime rule as numbers, and nothing else. The engine, the Pay rules page and the worked examples all read this, so what is shown is what is
/// calculated. All thresholds are paid minutes.
/// </summary>
/// <remarks>
/// Precedence (docs/pay-rules.md section 3): each paid minute is first banded by the daily rules (and the consecutive-hours rule), then the minutes
/// still regular count toward the weekly (or 14-day) threshold. A minute is never counted twice, and overtime and double time never stack.
/// </remarks>
/// <param name="DailyOtAfterMinutes">Minutes in a local day after which time is overtime, or null for no daily rule.</param>
/// <param name="DailyDtAfterMinutes">Minutes in a local day after which time is double time, or null.</param>
/// <param name="WeeklyOtAfterMinutes">Regular-class minutes in the week after which time is overtime, or null.</param>
/// <param name="SeventhDay">On the seventh consecutive day worked in the week the first <paramref name="DailyOtAfterMinutes"/> are overtime and the rest double time.</param>
/// <param name="ConsecutiveOtAfterMinutes">Minutes in an unbroken run of back-to-back shifts after which time is overtime, or null.</param>
/// <param name="Period">Whether a 14-day period applies.</param>
/// <param name="PeriodOtAfterMinutes">With <see cref="OvertimePeriod.FourteenDays"/>: regular-class minutes in the period after which time is overtime.</param>
/// <param name="DailyOnlyBelowWageMultiple">When set, the daily rules apply only while the regular pay rate is under this multiple of the minimum wage setting; above it, only the weekly rule applies.</param>
public sealed record OvertimeRuleDefinition(
    int? DailyOtAfterMinutes = null,
    int? DailyDtAfterMinutes = null,
    int? WeeklyOtAfterMinutes = null,
    bool SeventhDay = false,
    int? ConsecutiveOtAfterMinutes = null,
    OvertimePeriod Period = OvertimePeriod.Week,
    int? PeriodOtAfterMinutes = null,
    decimal? DailyOnlyBelowWageMultiple = null)
{
    /// <summary>The 14-day period of the 8/80 arrangement spans two timesheet weeks.</summary>
    public const int PeriodDays = 14;
}
