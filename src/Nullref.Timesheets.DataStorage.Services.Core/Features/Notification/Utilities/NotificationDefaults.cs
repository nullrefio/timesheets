namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Utilities;

/// <summary>What a person gets before they change anything, and the words shown for each kind in their settings.</summary>
public static class NotificationDefaults
{
    /// <summary>The consent wording shown beside the checkbox. The text a person agreed to is stored with their opt-in.</summary>
    public const string SmsConsentText =
        "I agree to receive text messages from Timesheets about timesheets, approvals, invoices and my account. " +
        "Message frequency varies. Message and data rates may apply. Reply STOP to opt out.";

    /// <summary>Kinds a person can switch on or off. Security and account messages are always sent by email.</summary>
    public static readonly IReadOnlyList<(NotificationKindConstants Kind, string Label, string Description, bool Email, bool Sms, bool Locked)> Kinds =
    [
        (NotificationKindConstants.ApprovalRequested, "Approval requests", "A timesheet is waiting for your decision.", true, true, false),
        (NotificationKindConstants.ApprovalReminder, "Approval reminders", "A timesheet has waited more than two days.", true, true, false),
        (NotificationKindConstants.ApprovalEscalated, "Approvals stuck", "A timesheet has waited six days for an approver.", true, false, false),
        (NotificationKindConstants.CorrectionRequested, "Correction requests", "A clinician asked to correct approved time.", true, true, false),
        (NotificationKindConstants.CorrectionDecided, "Correction decisions", "Your correction request was decided.", true, false, false),
        (NotificationKindConstants.TimesheetApproved, "Timesheet approved", "Your timesheet was approved.", true, false, false),
        (NotificationKindConstants.TimesheetRejected, "Timesheet rejected", "Your timesheet was sent back with a reason.", true, true, false),
        (NotificationKindConstants.TimesheetReady, "Week ready to submit", "A reminder when your week has hours and no submission.", true, true, false),
        (NotificationKindConstants.InvoiceIssued, "Invoices", "An invoice was issued to a facility you bill.", true, false, false),
        (NotificationKindConstants.InvoiceReminder, "Invoice reminders", "An invoice you bill is about to be due or is overdue.", true, false, false),
        (NotificationKindConstants.CredentialExpiring, "Credentials expiring", "A licence or certificate is about to expire.", true, true, false),
        (NotificationKindConstants.WeeklyDigest, "Weekly digest", "Monday morning's one-page summary of the business, with a PDF. On for administrators; others can opt in.", false, false, false),
        (NotificationKindConstants.ClockInReminder, "Clock reminders", "You are still clocked in, or a shift started with no punch.", false, true, false),
        (NotificationKindConstants.PasswordReset, "Password reset", "Password-reset links.", true, true, true),
        (NotificationKindConstants.AccountInvited, "Account invitations", "Invitations to set up your account.", true, true, true),
        (NotificationKindConstants.SignInLink, "Sign-in links", "One-time sign-in links.", true, true, true),
        (NotificationKindConstants.SecurityAlert, "Security alerts", "Failed sign-in attempts on your account.", true, false, true),
    ];

    public static (bool Email, bool Sms) For(NotificationKindConstants kind, UserRoleConstants? role = null)
    {
        // The weekly digest is the one kind that is on by default for a role: administrators get it unless they switch it off.
        if (kind == NotificationKindConstants.WeeklyDigest)
            return (role == UserRoleConstants.Admin, false);

        foreach (var item in Kinds)
            if (item.Kind == kind)
                return (item.Email, item.Sms);

        return (true, false);
    }

    /// <summary>True for kinds the person cannot switch off by email (they exist to secure the account).</summary>
    public static bool IsLocked(NotificationKindConstants kind) => Kinds.Any(x => x.Kind == kind && x.Locked);
}
