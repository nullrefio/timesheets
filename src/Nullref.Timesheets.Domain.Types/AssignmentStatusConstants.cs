namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// Where an assignment sits in its life. Stored as its underlying <c>int</c>, so the numeric values are contractual: append new
/// members, never renumber or reuse.
/// </summary>
public enum AssignmentStatusConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Draft")]
    [Description("Imported or started but not finished: rate card or overtime rule still to be completed.")]
    Draft = 1,

    [Display(Name = "Active")]
    [Description("Open for timesheets between its start and end dates.")]
    Active = 2,

    [Display(Name = "Completed")]
    [Description("Ran to its end date.")]
    Completed = 3,

    [Display(Name = "Cancelled")]
    [Description("Ended without being worked, or ended early by agreement.")]
    Cancelled = 4,
}
