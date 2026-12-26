namespace Nullref.Timesheets.Domain.Types;

/// <summary>Which kind of column a payroll code is written to: a count of hours, or a dollar amount.</summary>
public enum PayrollCodeSlotConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Hours")]
    [Description("Written as coded hours (a count of hours).")]
    Hours = 1,

    [Display(Name = "Earnings")]
    [Description("Written as a coded earning (a dollar amount).")]
    Earnings = 2,
}
