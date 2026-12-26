namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// The assignment's overtime rule being set or changed, with who and why. Append-only; the first row says how the assignment got its rule
/// (the state default, or an override of it).
/// </summary>
public class AssignmentRuleChange : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Reason = 500;
        public const int ActorName = 200;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid AssignmentId { get; set; }

    /// <summary>Unknown on the row written when the assignment was created.</summary>
    [Required]
    [EnumConstraint(typeof(OvertimeRuleConstants))]
    public OvertimeRuleConstants FromRule { get; set; } = OvertimeRuleConstants.Unknown;

    [Required]
    [EnumConstraint(typeof(OvertimeRuleConstants))]
    public OvertimeRuleConstants ToRule { get; set; } = OvertimeRuleConstants.None;

    [Required]
    [MaxLength(MaxLengthValues.Reason)]
    public string Reason { get; set; } = string.Empty;

    public Guid? ChangedByUserId { get; set; }

    [MaxLength(MaxLengthValues.ActorName)]
    public string? ChangedByName { get; set; }

    [Required]
    public DateTime ChangedTimestamp { get; set; }

    // Navigation properties
    public virtual Assignment Assignment { get; set; } = null!;
}
