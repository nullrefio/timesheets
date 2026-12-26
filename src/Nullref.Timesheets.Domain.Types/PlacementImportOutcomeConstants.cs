namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// What a placement import did with one placement. Stored nowhere; it is only reported back to the caller, but it is part of the
/// wire contract, so the numeric values are contractual: append new members, never renumber or reuse.
/// </summary>
public enum PlacementImportOutcomeConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Created")]
    [Description("A new draft assignment was created.")]
    Created = 1,

    [Display(Name = "Updated")]
    [Description("An imported assignment's dates or status changed.")]
    Updated = 2,

    [Display(Name = "Unchanged")]
    [Description("The assignment already matched; nothing was written.")]
    Unchanged = 3,

    [Display(Name = "Skipped")]
    [Description("Nothing was written; the code says why.")]
    Skipped = 4,
}
