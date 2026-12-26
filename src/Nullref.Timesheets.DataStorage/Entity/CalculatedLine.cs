namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// Pay-engine output for a timesheet: one line per rate type and rate pair. Replaced wholesale on every approval; never edited by hand.
/// </summary>
public class CalculatedLine : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "CalculatedLineTimesheetType", columnIndex: 0)]
    public Guid TimesheetId { get; set; }

    [Required]
    [EnumConstraint(typeof(RateTypeConstants))]
    [Indexed(name: "CalculatedLineTimesheetType", columnIndex: 1)]
    public RateTypeConstants RateType { get; set; } = RateTypeConstants.Regular;

    /// <summary>Paid minutes for an hourly type; 0 for a flat type.</summary>
    [Required]
    public int Minutes { get; set; }

    /// <summary>Shifts or days for a flat type; 0 for an hourly type.</summary>
    [Required]
    public decimal Units { get; set; }

    [Required]
    [Column(TypeName = DatabaseConstantValues.MoneyColumnType)]
    public decimal PayRate { get; set; }

    [Required]
    [Column(TypeName = DatabaseConstantValues.MoneyColumnType)]
    public decimal BillRate { get; set; }

    [Required]
    [Column(TypeName = DatabaseConstantValues.MoneyColumnType)]
    public decimal PayAmount { get; set; }

    [Required]
    [Column(TypeName = DatabaseConstantValues.MoneyColumnType)]
    public decimal BillAmount { get; set; }

    [Required]
    public int SortOrder { get; set; }

    // Navigation properties
    public virtual Timesheet Timesheet { get; set; }
}
