namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// What an approval_event row records. Stored as its underlying <c>int</c>, so the numeric values are contractual: append new
/// members, never renumber or reuse.
/// </summary>
public enum ApprovalEventTypeConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Submitted")]
    [Description("The clinician submitted the timesheet.")]
    Submitted = 1,

    [Display(Name = "Approved")]
    [Description("The approver approved it.")]
    Approved = 2,

    [Display(Name = "Rejected")]
    [Description("The approver rejected it with a reason.")]
    Rejected = 3,

    [Display(Name = "CorrectionSubmitted")]
    [Description("A correction to approved time was submitted.")]
    CorrectionSubmitted = 4,

    [Display(Name = "CorrectionApproved")]
    [Description("A correction to approved time was approved.")]
    CorrectionApproved = 5,

    [Display(Name = "CorrectionRejected")]
    [Description("A correction to approved time was rejected.")]
    CorrectionRejected = 6,

    [Display(Name = "Invoiced")]
    [Description("The timesheet was locked by an issued invoice.")]
    Invoiced = 7,

    [Display(Name = "Unlocked")]
    [Description("An invoice was voided and the timesheet came back to Approved.")]
    Unlocked = 8,

    [Display(Name = "CredentialOverride")]
    [Description("Staff submitted-through a credential gap with a reason.")]
    CredentialOverride = 9,
}
