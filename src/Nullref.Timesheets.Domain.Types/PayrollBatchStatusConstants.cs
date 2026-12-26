namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// Where a payroll batch sits in its life. Stored as its underlying <c>int</c>, so the numeric values are contractual: append new
/// members, never renumber or reuse.
/// </summary>
public enum PayrollBatchStatusConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Draft")]
    [Description("Built for a pay period but not exported.")]
    Draft = 1,

    [Display(Name = "Exported")]
    [Description("Exported to a file; its timesheets are in this batch and in no other.")]
    Exported = 2,
}
