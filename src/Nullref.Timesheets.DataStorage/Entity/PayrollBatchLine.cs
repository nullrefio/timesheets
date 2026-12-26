namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// One pay line in a batch. The pay ledger: what has been paid for a timesheet is the sum of these lines over exported batches.
/// </summary>
public class PayrollBatchLine : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Description = 500;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "PayrollBatchLineBatchSort", columnIndex: 0)]
    public Guid PayrollBatchId { get; set; }

    [Required]
    [Indexed(name: "PayrollBatchLineBatchSort", columnIndex: 1)]
    public int SortOrder { get; set; }

    [Required]
    [EnumConstraint(typeof(PayrollLineKindConstants))]
    public PayrollLineKindConstants Kind { get; set; } = PayrollLineKindConstants.Time;

    /// <summary>A bare Guid, as on InvoiceLine.</summary>
    [Indexed(name: "PayrollBatchLineTimesheet", columnIndex: 0)]
    public Guid? TimesheetId { get; set; }

    [Required]
    [Indexed]
    public Guid ClinicianId { get; set; }

    public Guid? AssignmentId { get; set; }

    public Guid? ExpenseId { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Description)]
    public string Description { get; set; } = string.Empty;

    // Nullable on purpose (expense lines have no rate type), so no [EnumConstraint]: it rejects null. The services only assign a real RateTypeConstants or null.
    public RateTypeConstants? RateType { get; set; }

    /// <summary>Negative on a credit.</summary>
    [Required]
    public int Minutes { get; set; }

    [Required]
    public decimal Units { get; set; }

    [Required]
    [Column(TypeName = DatabaseConstantValues.MoneyColumnType)]
    public decimal PayRate { get; set; }

    /// <summary>Gross; rounded at line level. Negative on a credit.</summary>
    [Required]
    [Column(TypeName = DatabaseConstantValues.MoneyColumnType)]
    public decimal Amount { get; set; }

    /// <summary>True for an allowance (meals, housing, per diem): the export maps it to a non-taxable earnings code.</summary>
    [Required]
    public bool NonTaxable { get; set; }

    // Navigation properties
    public virtual PayrollBatch PayrollBatch { get; set; }
}
