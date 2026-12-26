namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// What a <c>clock_punch</c> records. Stored as its underlying <c>int</c>; the values are contractual.
/// </summary>
public enum ClockPunchKindConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Clock in")]
    [Description("The clinician started a shift.")]
    ClockIn = 1,

    [Display(Name = "Clock out")]
    [Description("The clinician ended the shift; the shift entry is created from the session.")]
    ClockOut = 2,

    [Display(Name = "Start break")]
    [Description("An unpaid break began.")]
    BreakStart = 3,

    [Display(Name = "End break")]
    [Description("The unpaid break ended.")]
    BreakEnd = 4,
}
