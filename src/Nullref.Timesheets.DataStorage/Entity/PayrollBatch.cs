namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// A pay period's export: the approved time and reimbursable expenses handed to the payroll provider. Calculates gross only.
/// </summary>
public class PayrollBatch : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int ExportFileName = 200;
        public const int Notes = 2000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "PayrollBatchPeriod", columnIndex: 0)]
    public DateOnly PeriodStart { get; set; }

    [Required]
    [Indexed(name: "PayrollBatchPeriod", columnIndex: 1)]
    public DateOnly PeriodEnd { get; set; }

    public DateOnly? PayDate { get; set; }

    [Required]
    [EnumConstraint(typeof(PayrollBatchStatusConstants))]
    [Indexed]
    public PayrollBatchStatusConstants Status { get; set; } = PayrollBatchStatusConstants.Draft;

    public DateTime? ExportedTimestamp { get; set; }

    [MaxLength(MaxLengthValues.ExportFileName)]
    public string? ExportFileName { get; set; }

    [MaxLength(MaxLengthValues.Notes)]
    public string? Notes { get; set; }

    // Navigation properties
    public virtual ICollection<Timesheet> TimesheetList { get; set; } = [];
    public virtual ICollection<PayrollBatchLine> PayrollBatchLineList { get; set; } = [];
}
