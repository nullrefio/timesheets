namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// One billed line. The billing ledger: what has been billed for a timesheet is the sum of these lines over issued invoices, which is how a later correction becomes a credit or debit.
/// </summary>
public class InvoiceLine : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Description = 500;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "InvoiceLineInvoiceSort", columnIndex: 0)]
    public Guid InvoiceId { get; set; }

    [Required]
    [Indexed(name: "InvoiceLineInvoiceSort", columnIndex: 1)]
    public int SortOrder { get; set; }

    [Required]
    [EnumConstraint(typeof(InvoiceLineKindConstants))]
    public InvoiceLineKindConstants Kind { get; set; } = InvoiceLineKindConstants.Time;

    /// <summary>The timesheet this bills. A bare Guid, so the ledger survives anything done to the timesheet.</summary>
    [Indexed(name: "InvoiceLineTimesheet", columnIndex: 0)]
    public Guid? TimesheetId { get; set; }

    public Guid? ClinicianId { get; set; }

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
    public decimal BillRate { get; set; }

    /// <summary>Rounded at line level, half away from zero. Negative on a credit.</summary>
    [Required]
    [Column(TypeName = DatabaseConstantValues.MoneyColumnType)]
    public decimal Amount { get; set; }

    // Navigation properties
    public virtual Invoice Invoice { get; set; }
}
