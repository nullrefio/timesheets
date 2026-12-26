namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Templates;

/// <summary>
/// Every message the system sends, one template per <see cref="NotificationKindConstants"/>, and a sample data set per kind
/// (used by the tests, and later by the marketing site, so what is shown there is rendered by the same code).
/// </summary>
public static class NotificationTemplates
{
    private static readonly Dictionary<NotificationKindConstants, NotificationTemplate> s_templates = new[]
    {
        new NotificationTemplate(
            NotificationKindConstants.ApprovalRequested,
            "Timesheet ready: {{clinician}}, {{week}} · {{hours}} h",
            "{{clinician}} submitted time at {{facility}}. Review and approve it.",
            [
                "{{clinician}} submitted time for the week of {{week}} at {{facility}}: {{hours}} hours.",
                "Review it and approve or reject it with the button below. The link works once and expires in {{expiresDays}} days.",
            ],
            "Review and approve", "url",
            "{{clinician}}'s timesheet for {{week}} is ready: {{hours}} h. Approve: {{shortUrl}}{{replyHint}}"),

        new NotificationTemplate(
            NotificationKindConstants.ApprovalReminder,
            "Reminder: {{clinician}}'s timesheet, {{week}}, is waiting",
            "It has been waiting for your decision.",
            [
                "{{clinician}}'s timesheet for the week of {{week}} at {{facility}} ({{hours}} hours) is still waiting for your decision.",
                "The link works once and expires in {{expiresDays}} days.",
            ],
            "Review and approve", "url",
            "Reminder: {{clinician}}'s timesheet ({{week}}, {{hours}} h) still needs approval: {{shortUrl}}{{replyHint}}"),

        new NotificationTemplate(
            NotificationKindConstants.TimesheetApproved,
            "Approved: your timesheet for {{week}}",
            "Thank you. No further action is needed.",
            ["Your timesheet for the week of {{week}} at {{facility}} ({{hours}} hours) was approved.", "Thank you. No further action is needed."],
            "Open timesheet", "url",
            null),

        new NotificationTemplate(
            NotificationKindConstants.TimesheetRejected,
            "Rejected: your timesheet for {{week}}",
            "It was sent back with a reason.",
            ["Your timesheet for the week of {{week}} at {{facility}} was rejected.", "Reason: {{reason}}", "Please correct the entries and submit it again."],
            "Fix and resubmit", "url",
            "Your timesheet for {{week}} was rejected: {{reason}} {{shortUrl}}"),

        new NotificationTemplate(
            NotificationKindConstants.CorrectionRequested,
            "Correction to review: {{clinician}}, {{week}}",
            "{{clinician}} asked to correct approved time.",
            [
                "{{clinician}} asked to correct time already approved for the week of {{week}} at {{facility}}.",
                "Review the change with the button below. The link works once and expires in {{expiresDays}} days.",
            ],
            "Review the correction", "url",
            "{{clinician}} asked to correct approved time ({{week}}). Review: {{shortUrl}}"),

        new NotificationTemplate(
            NotificationKindConstants.CorrectionDecided,
            "Your correction was {{outcome}}",
            "The decision on your correction request.",
            ["Your correction request for the week of {{week}} was {{outcome}}.", "{{detail}}"],
            "Open timesheet", "url",
            "Your correction for {{week}} was {{outcome}}."),

        new NotificationTemplate(
            NotificationKindConstants.InvoiceIssued,
            "Invoice {{invoiceNumber}} from {{agency}}",
            "{{total}} due {{dueDate}}.",
            ["Invoice {{invoiceNumber}} for {{facility}} totals {{total}} and is due {{dueDate}}.", "Please quote the invoice number when you pay."],
            "Pay invoice", "url",
            null),

        new NotificationTemplate(
            NotificationKindConstants.PasswordReset,
            "Reset your Timesheets password",
            "The link works once and expires in {{expiresMinutes}} minutes.",
            ["Someone asked to reset the password for {{name}}'s Timesheets account. If it was you, choose a new password with the button below.", "The link works once and expires in {{expiresMinutes}} minutes. If you did not ask, you can ignore this message."],
            "Choose a new password", "url",
            "Reset your Timesheets password (expires in {{expiresMinutes}} min): {{shortUrl}}"),

        new NotificationTemplate(
            NotificationKindConstants.AccountInvited,
            "You're invited to Timesheets",
            "Set a password to sign in.",
            ["{{name}}, you have been invited to Timesheets as {{role}}.", "Set your password with the button below. The link works once and expires in {{expiresDays}} days."],
            "Set your password", "url",
            "{{name}}, you're invited to Timesheets. Set your password: {{shortUrl}}"),

        new NotificationTemplate(
            NotificationKindConstants.SignInLink,
            "Your Timesheets sign-in link",
            "The link works once and expires in {{expiresMinutes}} minutes.",
            ["Use the button below to sign in to Timesheets. The link works once and expires in {{expiresMinutes}} minutes.", "If you did not ask for it, you can ignore this message."],
            "Sign in", "url",
            "Your Timesheets sign-in link (expires in {{expiresMinutes}} min): {{shortUrl}}"),

        new NotificationTemplate(
            NotificationKindConstants.CredentialExpiring,
            "{{subject}}",
            "{{preheader}}",
            ["{{name}}, {{summary}}", "{{advice}}"],
            "Open credentials", "url",
            "{{smsText}} {{shortUrl}}"),

        new NotificationTemplate(
            NotificationKindConstants.WeeklyDigest,
            "Your week at a glance: {{weekLabel}}",
            "{{preheader}}",
            ["{{intro}}", "{{highlights}}", "The one-page digest is attached as a PDF."],
            "Open the overview", "url",
            null),

        new NotificationTemplate(
            NotificationKindConstants.ClockInReminder,
            "{{subject}}",
            "{{message}}",
            ["{{message}}", "Open your week to fix it or clock out."],
            "Open my week", "url",
            "{{message}} {{shortUrl}}"),

        new NotificationTemplate(
            NotificationKindConstants.SecurityAlert,
            "Someone tried to sign in to your account",
            "Several sign-in attempts failed.",
            ["There were several failed attempts to sign in to the Timesheets account for {{name}} at {{time}}. The account is locked for {{lockMinutes}} minutes.", "If it was you, wait and try again. If it was not, you can reset your password at any time."],
            "Reset my password", "url",
            null),

        new NotificationTemplate(
            NotificationKindConstants.TimesheetReady,
            "Your week is ready to submit",
            "{{hours}} hours at {{facility}}.",
            ["Your timesheet for the week of {{week}} at {{facility}} is ready to submit: {{hours}} hours.", "Check the entries and submit it with the button below."],
            "Open my week", "url",
            "Your timesheet for {{week}} is ready to submit: {{hours}} h. {{shortUrl}}"),

        new NotificationTemplate(
            NotificationKindConstants.ApprovalEscalated,
            "No decision yet: {{clinician}}'s timesheet, {{week}}, {{facility}}",
            "It has waited {{waitingDays}} days.",
            [
                "{{clinician}}'s timesheet for the week of {{week}} at {{facility}} ({{hours}} hours) has been waiting {{waitingDays}} days, and the approvers who were asked have not decided it.",
                "Open it to ask again, or to decide it yourself if you have agreed that with the facility.",
            ],
            "Open the timesheet", "url",
            "{{clinician}}'s timesheet at {{facility}} ({{week}}) has waited {{waitingDays}} days. {{shortUrl}}"),

        new NotificationTemplate(
            NotificationKindConstants.InvoiceReminder,
            "Invoice {{invoiceNumber}} {{timing}}",
            "{{amountDue}} outstanding, due {{dueDate}}.",
            [
                "Invoice {{invoiceNumber}} for {{facility}} has {{amountDue}} outstanding and {{timing}} (due {{dueDate}}).",
                "If you have already paid it, thank you, and please ignore this message. Otherwise please quote the invoice number when you pay.",
            ],
            "Pay invoice", "url",
            null),
    }.ToDictionary(x => x.Kind);

    public static IReadOnlyCollection<NotificationKindConstants> Kinds => s_templates.Keys;

    public static RenderedNotification Render(NotificationKindConstants kind, NotificationData data, InvoiceSettings agency)
    {
        if (!s_templates.TryGetValue(kind, out var template))
            throw new InvalidOperationException($"There is no message template for {kind}.");

        return template.Render(data, agency);
    }

    /// <summary>A kind's words filled with its <see cref="SampleData"/>, for the public site.</summary>
    public static NotificationPreview Preview(NotificationKindConstants kind)
        => s_templates.TryGetValue(kind, out var template)
            ? template.Preview(SampleData(kind))
            : throw new InvalidOperationException($"There is no message template for {kind}.");

    /// <summary>Realistic values for every token of a kind, for tests and for showing a message before any exists.</summary>
    public static NotificationData SampleData(NotificationKindConstants kind)
    {
        var data = new NotificationData()
            .With("clinician", "Jordan Lee").With("week", "Oct 19-25").With("facility", "Mercy General").With("hours", "36.0")
            .With("expiresDays", "7").With("expiresMinutes", "60").With("url", "https://timesheets.example/approve/abc123").With("shortUrl", "https://ts.example/a/7KQ2MXP4D8RN")
            .With("waitingDays", "6").With("replyHint", " Reply YES to approve.").With("reason", "The Tuesday shift is missing its break.").With("outcome", "approved").With("detail", "The corrected time now counts.")
            .With("invoiceNumber", "INV-2026-0142").With("agency", "Your Agency Name").With("total", "$12,480.00").With("dueDate", "Nov 21, 2026")
            .With("name", "Dana Ruiz").With("role", "Approver").With("credential", "RN licence (CA)").With("expires", "Nov 30, 2026").With("days", "30")
            .With("weekLabel", "Oct 19-25").With("preheader", "$48,210.00 billed last week.").With("intro", "Last week (Oct 19-25) $48,210.00 was billed on 812.0 approved hours.").With("highlights", "3 timesheet(s) are waiting for approval.")
            .With("timing", "is due in 3 days").With("amountDue", "$12,480.00").With("subject", "You are still clocked in").With("message", "You clocked in at Mercy General at 6:58 AM and have not clocked out.")
            .With("preheader", "Renew it before Nov 30, 2026.").With("summary", "your RN licence (CA) expires on Nov 30, 2026 (in 30 days).").With("advice", "Upload the renewed document so your next shifts are not held up.").With("smsText", "Your RN licence (CA) expires Nov 30. Upload the renewal:").With("time", "9:14 AM").With("lockMinutes", "15");

        _ = kind;
        return data;
    }
}
