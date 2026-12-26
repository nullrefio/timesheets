namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// An emailed private link letting a facility approver approve or reject one timesheet without signing in. Only the token hash is stored; it expires and works once.
/// </summary>
public class ApprovalLink : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int TokenHash = 100;
        public const int ShortCode = 16;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid TimesheetId { get; set; }

    /// <summary>The approver account the link was sent to. A bare Guid.</summary>
    [Required]
    [Indexed]
    public Guid ApproverUserId { get; set; }

    /// <summary>SHA-256 of the token, base64. The token itself is never stored.</summary>
    [Required]
    [MaxLength(MaxLengthValues.TokenHash)]
    [Indexed(name: "ApprovalLinkTokenHash", columnIndex: 0, isUnique: true)]
    public string TokenHash { get; set; } = string.Empty;

    /// <summary>
    /// A short code standing for the same link, for a text message (<c>/a/{code}</c>). It shares the link's expiry and single use. Null on rows made before texts existed.
    /// </summary>
    [MaxLength(MaxLengthValues.ShortCode)]
    [Indexed(name: "ApprovalLinkShortCode", columnIndex: 0, isUnique: true)]
    public string? ShortCode { get; set; }

    [Required]
    public DateTime ExpiresTimestamp { get; set; }

    public DateTime? UsedTimestamp { get; set; }

    // Navigation properties
    public virtual Timesheet Timesheet { get; set; }
}
