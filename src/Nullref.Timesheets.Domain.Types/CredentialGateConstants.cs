namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// What a facility does when a clinician submits time for a day on which a required credential was expired or missing. Stored as its underlying <c>int</c>, so the
/// numeric values are contractual: append new members, never renumber or reuse.
/// </summary>
public enum CredentialGateConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Block")]
    [Description("The timesheet cannot be submitted until the credential is renewed or staff override the gate.")]
    Block = 1,

    [Display(Name = "Warn")]
    [Description("The timesheet is submitted and the clinician and approver see the gap.")]
    Warn = 2,
}

/// <summary>Why a required credential does not cover a worked day. Stored as its underlying <c>int</c>; append only.</summary>
public enum CredentialIssueKindConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Missing")]
    [Description("The clinician has no credential of this type on file (or none for the facility's state).")]
    Missing = 1,

    [Display(Name = "Expired")]
    [Description("The credential on file had expired, or had not started, on the day worked.")]
    Expired = 2,
}
