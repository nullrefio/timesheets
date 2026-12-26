namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// Who signed a <c>timesheet_attestation</c>. Stored as its underlying <c>int</c>; the values are contractual.
/// </summary>
public enum AttestationRoleConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Clinician")]
    [Description("The clinician certified the hours and expenses when submitting.")]
    Clinician = 1,

    [Display(Name = "Approver")]
    [Description("The facility approver approved the hours and expenses.")]
    Approver = 2,
}
