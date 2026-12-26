namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// A facility invoice for a period. A draft has no number; issuing assigns the next gap-free number for the year and locks its timesheets.
/// </summary>
public class Invoice : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int InvoiceNumber = 20;
        public const int VoidReason = 1000;
        public const int Notes = 2000;
        public const int PaymentUrl = 500;
        public const int ExternalId = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "InvoiceFacilityStatus", columnIndex: 0)]
    [Indexed(name: "InvoiceFacilityPeriod", columnIndex: 0)]
    public Guid FacilityId { get; set; }

    [Required]
    [EnumConstraint(typeof(InvoiceStatusConstants))]
    [Indexed(name: "InvoiceFacilityStatus", columnIndex: 1)]
    [Indexed(name: "InvoiceStatusIssued", columnIndex: 0)]
    public InvoiceStatusConstants Status { get; set; } = InvoiceStatusConstants.Draft;

    /// <summary>e.g. 2026-000123. Null while a draft. Unique among issued invoices (filtered index, see InvoiceConfiguration).</summary>
    [MaxLength(MaxLengthValues.InvoiceNumber)]
    public string? InvoiceNumber { get; set; }

    /// <summary>The calendar year the number was drawn from.</summary>
    public int? InvoiceYear { get; set; }

    [Required]
    [Indexed(name: "InvoiceFacilityPeriod", columnIndex: 1)]
    public DateOnly PeriodStart { get; set; }

    [Required]
    public DateOnly PeriodEnd { get; set; }

    [Indexed(name: "InvoiceStatusIssued", columnIndex: 1)]
    public DateTime? IssuedTimestamp { get; set; }

    /// <summary>The sum of the line amounts. Kept up to date by <c>DerivedTotals</c> so lists can sort on it.</summary>
    [Required]
    [Column(TypeName = DatabaseConstantValues.MoneyColumnType)]
    public decimal Total { get; set; }

    public DateOnly? DueDate { get; set; }

    public DateTime? PaidTimestamp { get; set; }

    public DateTime? VoidedTimestamp { get; set; }

    [MaxLength(MaxLengthValues.VoidReason)]
    public string? VoidReason { get; set; }

    [MaxLength(MaxLengthValues.Notes)]
    public string? Notes { get; set; }

    /// <summary>The sum of the payments recorded against the invoice. Kept up to date by the service so lists can sort on it.</summary>
    [Required]
    [Column(TypeName = DatabaseConstantValues.MoneyColumnType)]
    public decimal PaidAmount { get; set; }

    /// <summary>The card and ACH payment page made when the invoice was issued. Null when no provider is configured or it failed.</summary>
    [MaxLength(MaxLengthValues.PaymentUrl)]
    public string? PaymentUrl { get; set; }

    /// <summary>The provider's id for the payment page.</summary>
    [MaxLength(MaxLengthValues.ExternalId)]
    public string? PaymentLinkId { get; set; }

    /// <summary>When the invoice was last emailed to the facility's billing contacts.</summary>
    public DateTime? SentTimestamp { get; set; }

    /// <summary>The last reminder sent: 0 none, 1 three days before the due date, 2 on it, 3 seven days after, 4 fourteen days after.</summary>
    [Required]
    public int ReminderStage { get; set; }

    /// <summary>The invoice's id in the accounting system once it has been synced.</summary>
    [MaxLength(MaxLengthValues.ExternalId)]
    public string? AccountingExternalId { get; set; }

    // Navigation properties
    public virtual Facility Facility { get; set; }
    public virtual ICollection<InvoicePayment> InvoicePaymentList { get; set; } = [];
    public virtual ICollection<Timesheet> TimesheetList { get; set; } = [];
    public virtual ICollection<InvoiceLine> InvoiceLineList { get; set; } = [];
}
