namespace Nullref.Timesheets.Domain.Types;

/// <summary>What looks unusual about a timesheet (Step 40). Stored as its underlying <c>int</c>, so the numeric values are contractual: append new members, never renumber or reuse.</summary>
public enum TimesheetFlagKindConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Shift over 16 hours")]
    LongShift = 1,

    [Display(Name = "Under 8 hours between shifts")]
    ShortRest = 2,

    [Display(Name = "Overlaps another assignment")]
    OverlapsOtherAssignment = 3,

    [Display(Name = "Over the usual shift length")]
    OverTemplate = 4,

    [Display(Name = "No break on a long shift")]
    NoBreak = 5,

    [Display(Name = "Clocked in outside the fence")]
    PunchOutsideFence = 6,

    [Display(Name = "Credential check cleared by staff")]
    CredentialOverride = 7,

    [Display(Name = "Expenses over the facility's limit")]
    ExpenseOverPolicy = 8,

    [Display(Name = "Weekend or holiday without a holiday rate")]
    HolidayWithoutRate = 9,
}

/// <summary>How much a flag matters. Stored as its underlying <c>int</c>; append only. Higher is more serious.</summary>
public enum FlagSeverityConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Note")]
    Info = 1,

    [Display(Name = "Check")]
    Warning = 2,

    [Display(Name = "Look closely")]
    Alert = 3,
}
