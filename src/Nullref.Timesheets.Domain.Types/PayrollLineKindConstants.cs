namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// What a payroll batch line pays. Stored as its underlying <c>int</c>, so the numeric values are contractual: append new
/// members, never renumber or reuse.
/// </summary>
public enum PayrollLineKindConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Time")]
    [Description("Worked time from a calculated line.")]
    Time = 1,

    [Display(Name = "Expense")]
    [Description("A reimbursable expense.")]
    Expense = 2,

    [Display(Name = "Adjustment")]
    [Description("A credit or debit for a correction made after an earlier batch was exported.")]
    Adjustment = 3,
}
