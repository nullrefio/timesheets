namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// Whether a shift entry is an ordinary entry or a correction, and where a correction is in
/// approval. Stored as its underlying <c>int</c>; the values are contractual.
/// </summary>
public enum CorrectionStatusConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Not applicable")]
    [Description("An ordinary entry, not a correction.")]
    NotApplicable = 1,

    [Display(Name = "Pending")]
    [Description("A correction waiting for the approver; it does not count yet.")]
    Pending = 2,

    [Display(Name = "Approved")]
    [Description("An approved correction; it replaces the entry it adjusts.")]
    Approved = 3,

    [Display(Name = "Rejected")]
    [Description("A rejected correction; ignored.")]
    Rejected = 4,
}
