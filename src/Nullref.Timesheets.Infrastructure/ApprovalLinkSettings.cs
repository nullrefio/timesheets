namespace Nullref.Timesheets.Infrastructure;

/// <summary>
/// Bound from the <c>ApprovalLink</c> configuration section (PLAN.md D3): the emailed private link
/// a facility approver uses to approve or reject a single timesheet without signing in.
/// </summary>
public class ApprovalLinkSettings
{
    /// <summary>How long a link works. The plan fixes this at seven days.</summary>
    public int ExpirationDays { get; set; } = 7;

    /// <summary>A submitted timesheet still waiting after this many days is reminded about daily.</summary>
    public int ReminderAfterDays { get; set; } = 2;

    /// <summary>After this many days without a decision the backup approvers are asked too.</summary>
    public int BackupAfterDays { get; set; } = 4;

    /// <summary>After this many days without a decision the account managers are alerted.</summary>
    public int EscalateAfterDays { get; set; } = 6;

    /// <summary>
    /// The website origin the link points at, e.g. <c>https://timesheets.example.com</c>. The token
    /// is appended as <c>/approve/{token}</c>. Empty in a fresh checkout; the notification seam
    /// does not log the link above Debug level.
    /// </summary>
    public string WebsiteBaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// The origin of the short links sent by text (<c>{origin}/a/{code}</c>). Falls back to <see cref="WebsiteBaseUrl"/> when empty.
    /// </summary>
    public string ShortLinkBaseUrl { get; set; } = string.Empty;
}
