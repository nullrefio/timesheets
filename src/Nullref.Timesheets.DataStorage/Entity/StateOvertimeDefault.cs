namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// The overtime preset a new assignment starts with for a facility in a state. A row here replaces the built-in default for that state
/// (<c>StateOvertimeDefaults</c> in the service layer); a state with neither gets the federal weekly rule.
/// </summary>
public class StateOvertimeDefault : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int State = 2;
        public const int Note = 300;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>Two-letter postal abbreviation, upper case. Unique.</summary>
    [Required]
    [MaxLength(MaxLengthValues.State)]
    public string State { get; set; } = string.Empty;

    [Required]
    [EnumConstraint(typeof(OvertimeRuleConstants))]
    public OvertimeRuleConstants Rule { get; set; } = OvertimeRuleConstants.Weekly40;

    /// <summary>Why, in a sentence the assignment form shows next to the default.</summary>
    [MaxLength(MaxLengthValues.Note)]
    public string? Note { get; set; }
}
