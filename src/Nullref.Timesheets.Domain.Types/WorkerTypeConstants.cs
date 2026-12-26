namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// How the clinician is engaged, which decides how payroll treats the pay. Stored as its underlying <c>int</c>, so the numeric values are contractual: append new
/// members, never renumber or reuse.
/// </summary>
public enum WorkerTypeConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "W2")]
    [Description("Employee on the payroll provider's W-2 payroll.")]
    W2 = 1,

    [Display(Name = "Contractor1099")]
    [Description("Independent contractor paid on a 1099.")]
    Contractor1099 = 2,
}
