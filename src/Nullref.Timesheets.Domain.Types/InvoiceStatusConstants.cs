namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// Where a facility invoice sits in its life. Stored as its underlying <c>int</c>, so the numeric values are contractual: append new
/// members, never renumber or reuse.
/// </summary>
public enum InvoiceStatusConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Draft")]
    [Description("Built from approved time but not issued; has no number and can be rebuilt or deleted.")]
    Draft = 1,

    [Display(Name = "Issued")]
    [Description("Numbered and sent; the lines and the timesheets they came from are locked.")]
    Issued = 2,

    [Display(Name = "Paid")]
    [Description("Settled by the facility.")]
    Paid = 3,

    [Display(Name = "Void")]
    [Description("Cancelled after issue; the number is kept and the timesheets are unlocked.")]
    Void = 4,
}
