namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// A dated wage a rule compares the regular pay rate with: today only the Nevada minimum wage (<see cref="NevadaMinimumWage"/>), because Nevada's daily
/// overtime applies only below 1.5 times it. The most recent row on or before the week's first day applies; with no row early enough, the earliest does.
/// </summary>
public class OvertimeWageSetting : AuditableEntityBase
{
    public const string NevadaMinimumWage = "NevadaMinimumWage";

    public readonly struct MaxLengthValues
    {
        public const int Key = 50;
        public const int Note = 300;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.Key)]
    [Indexed(name: "OvertimeWageSettingKeyDate", columnIndex: 0)]
    public string Key { get; set; } = string.Empty;

    /// <summary>First day the wage applies.</summary>
    [Required]
    [Indexed(name: "OvertimeWageSettingKeyDate", columnIndex: 1)]
    public DateOnly EffectiveFrom { get; set; }

    /// <summary>Dollars per hour.</summary>
    [Required]
    [Column(TypeName = "numeric(8,2)")]
    public decimal Amount { get; set; }

    /// <summary>Where the figure comes from.</summary>
    [MaxLength(MaxLengthValues.Note)]
    public string? Note { get; set; }
}
