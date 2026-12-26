namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// How often the agency pays its clinicians. Stored as its underlying <c>int</c>, so the numeric values are contractual: append new members,
/// never renumber or reuse.
/// </summary>
public enum PayFrequencyConstants
{
    [Display(Name = "Not set")]
    [Description("No pay schedule has been entered.")]
    Unknown = 0,

    [Display(Name = "Weekly")]
    [Description("Every week, on the weekday of the anchor pay date.")]
    Weekly = 1,

    [Display(Name = "Every two weeks")]
    [Description("Every 14 days, counted from the anchor pay date.")]
    BiWeekly = 2,

    [Display(Name = "Twice a month")]
    [Description("On the 15th and the last day of each month.")]
    SemiMonthly = 3,
}
