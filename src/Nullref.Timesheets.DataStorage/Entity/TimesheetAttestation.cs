namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// A signature on a timesheet: the clinician's certification at submit, or the approver's sign-off at approval. Append-only; the
/// statement text is kept as it was shown, so a later wording change cannot rewrite what someone agreed to.
/// </summary>
public class TimesheetAttestation : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int TypedName = 200;
        public const int StatementText = 500;
        public const int IpAddress = 64;
        public const int UserAgent = 500;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid TimesheetId { get; set; }

    [Required]
    [EnumConstraint(typeof(AttestationRoleConstants))]
    public AttestationRoleConstants Role { get; set; } = AttestationRoleConstants.Clinician;

    /// <summary>The signing account. A bare Guid with no FK, so the record outlives the account.</summary>
    public Guid? UserId { get; set; }

    /// <summary>The name as typed (or, for an approver who was not asked to type it, the account's name).</summary>
    [Required]
    [MaxLength(MaxLengthValues.TypedName)]
    public string TypedName { get; set; } = string.Empty;

    /// <summary>True when the person typed the name; false when it is the account's name recorded without typing.</summary>
    [Required]
    public bool WasTyped { get; set; }

    /// <summary>Which wording of the statement was shown.</summary>
    [Required]
    public int StatementVersion { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.StatementText)]
    public string StatementText { get; set; } = string.Empty;

    /// <summary>The timesheet's submission number at the time (1 for the first submit), so a resubmit gets its own signature.</summary>
    [Required]
    public int SubmissionNumber { get; set; }

    [Required]
    public DateTime AttestedTimestamp { get; set; }

    /// <summary>The caller's address, when the request pipeline recorded one (a job or a test has none).</summary>
    [MaxLength(MaxLengthValues.IpAddress)]
    public string? IpAddress { get; set; }

    [MaxLength(MaxLengthValues.UserAgent)]
    public string? UserAgent { get; set; }

    /// <summary>True when an approver signed from the emailed private link.</summary>
    [Required]
    public bool ViaApprovalLink { get; set; }

    // Navigation properties
    public virtual Timesheet Timesheet { get; set; }
}
