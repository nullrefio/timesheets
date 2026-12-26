namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// What one unit of a stipend rate line is: a worked day, or a whole week. Stored as its underlying <c>int</c>, so the numeric values are contractual: append new
/// members, never renumber or reuse.
/// </summary>
public enum StipendUnitConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Day")]
    [Description("The rate is paid for each day with a worked shift.")]
    Day = 1,

    [Display(Name = "Week")]
    [Description("The rate is paid for each week with a worked shift, prorated for the days of a partial first or last week.")]
    Week = 2,
}
