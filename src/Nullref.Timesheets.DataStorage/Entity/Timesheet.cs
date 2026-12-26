namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// One assignment, one week. Holds the approval status; entries and expenses hang off it. Invoiced and exported timesheets are locked.
/// </summary>
public class Timesheet : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "TimesheetAssignmentWeek", columnIndex: 0, isUnique: true)]
    public Guid AssignmentId { get; set; }

    /// <summary>The facility-local date the week starts on.</summary>
    [Required]
    [Indexed(name: "TimesheetAssignmentWeek", columnIndex: 1, isUnique: true)]
    [Indexed(name: "TimesheetWeekStatus", columnIndex: 0)]
    [Indexed(name: "TimesheetStatusWeek", columnIndex: 1)]
    public DateOnly WeekStart { get; set; }

    [Required]
    [EnumConstraint(typeof(TimesheetStatusConstants))]
    [Indexed(name: "TimesheetWeekStatus", columnIndex: 1)]
    [Indexed(name: "TimesheetStatusWeek", columnIndex: 0)]
    public TimesheetStatusConstants Status { get; set; } = TimesheetStatusConstants.Draft;

    public DateTime? SubmittedTimestamp { get; set; }

    public DateTime? ApprovedTimestamp { get; set; }

    /// <summary>
    /// Paid minutes of the effective entries. Kept up to date by <c>DerivedTotals</c> on every save that touches the entries, so lists can
    /// sort and total on it without loading the entries.
    /// </summary>
    [Required]
    public int PaidMinutes { get; set; }

    /// <summary>What the stored calculation bills. Null until a calculation exists. Kept up to date by <c>DerivedTotals</c>.</summary>
    [Column(TypeName = DatabaseConstantValues.MoneyColumnType)]
    public decimal? BillTotal { get; set; }

    /// <summary>The invoice that locked this timesheet; null until one is issued, and cleared when it is voided.</summary>
    [Indexed]
    public Guid? InvoiceId { get; set; }

    /// <summary>The exported payroll batch that carries this timesheet's time; a timesheet is in at most one.</summary>
    [Indexed]
    public Guid? PayrollBatchId { get; set; }

    // Navigation properties
    public virtual Assignment Assignment { get; set; }
    public virtual Invoice? Invoice { get; set; }
    public virtual PayrollBatch? PayrollBatch { get; set; }
    public virtual ICollection<ShiftEntry> ShiftEntryList { get; set; } = [];
    public virtual ICollection<ApprovalEvent> ApprovalEventList { get; set; } = [];
    public virtual ICollection<TimesheetAttestation> AttestationList { get; set; } = [];
    public virtual ICollection<TimesheetDocument> DocumentList { get; set; } = [];
    public virtual ICollection<ApprovalLink> ApprovalLinkList { get; set; } = [];
    public virtual ICollection<TimesheetFlag> FlagList { get; set; } = [];
    public virtual ICollection<Expense> ExpenseList { get; set; } = [];
    public virtual ICollection<CalculatedLine> CalculatedLineList { get; set; } = [];
}
