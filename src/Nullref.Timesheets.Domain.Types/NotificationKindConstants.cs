namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// The reason a notification is sent, so the seam can pick a template. Stored as its underlying <c>int</c>, so the numeric values are contractual: append new
/// members, never renumber or reuse.
/// </summary>
public enum NotificationKindConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "ApprovalRequested")]
    [Description("A timesheet is waiting for approval.")]
    ApprovalRequested = 1,

    [Display(Name = "ApprovalReminder")]
    [Description("A timesheet has waited more than two days.")]
    ApprovalReminder = 2,

    [Display(Name = "TimesheetApproved")]
    [Description("A timesheet was approved.")]
    TimesheetApproved = 3,

    [Display(Name = "TimesheetRejected")]
    [Description("A timesheet was rejected.")]
    TimesheetRejected = 4,

    [Display(Name = "InvoiceIssued")]
    [Description("An invoice was issued.")]
    InvoiceIssued = 5,

    [Display(Name = "PasswordReset")]
    [Description("A password-reset link was requested.")]
    PasswordReset = 6,

    [Display(Name = "AccountInvited")]
    [Description("A new account was invited.")]
    AccountInvited = 7,

    [Display(Name = "CorrectionRequested")]
    [Description("A clinician asked for a correction to approved time.")]
    CorrectionRequested = 8,

    [Display(Name = "CorrectionDecided")]
    [Description("A correction request was approved or rejected.")]
    CorrectionDecided = 9,

    [Display(Name = "SignInLink")]
    [Description("A one-time sign-in link was requested.")]
    SignInLink = 10,

    [Display(Name = "CredentialExpiring")]
    [Description("A licence or certificate is about to expire.")]
    CredentialExpiring = 11,

    [Display(Name = "WeeklyDigest")]
    [Description("The weekly owner digest.")]
    WeeklyDigest = 12,

    [Display(Name = "ClockInReminder")]
    [Description("A reminder to clock in or out.")]
    ClockInReminder = 13,

    [Display(Name = "SecurityAlert")]
    [Description("Someone tried to sign in to the account.")]
    SecurityAlert = 14,

    [Display(Name = "TimesheetReady")]
    [Description("A clinician's week is ready to submit.")]
    TimesheetReady = 15,

    [Display(Name = "ApprovalEscalated")]
    [Description("A timesheet has waited so long that the account manager is asked to step in.")]
    ApprovalEscalated = 16,

    [Display(Name = "InvoiceReminder")]
    [Description("An issued invoice is about to be due, is due, or is overdue.")]
    InvoiceReminder = 17,
}
