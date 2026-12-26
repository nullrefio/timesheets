namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// A mileage, travel or lodging expense recorded against a timesheet. Approved with the timesheet; billable ones go on the invoice, all of them go to payroll as reimbursements.
/// </summary>
public class Expense : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Description = 500;
        public const int Place = 200;
        public const int AdjustmentReason = 500;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid TimesheetId { get; set; }

    [Required]
    [EnumConstraint(typeof(ExpenseTypeConstants))]
    public ExpenseTypeConstants ExpenseType { get; set; } = ExpenseTypeConstants.Other;

    [Required]
    public DateOnly ExpenseDate { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Description)]
    public string Description { get; set; } = string.Empty;

    /// <summary>What the clinician is reimbursed. For mileage it is miles times the pay rate, set by the server.</summary>
    [Required]
    [Column(TypeName = DatabaseConstantValues.MoneyColumnType)]
    public decimal PayAmount { get; set; }

    /// <summary>What the facility is charged when <see cref="IsBillable"/>: miles times the bill rate for mileage, otherwise the pay amount plus the facility's markup.</summary>
    [Required]
    [Column(TypeName = DatabaseConstantValues.MoneyColumnType)]
    public decimal BillAmount { get; set; }

    /// <summary>Miles driven, for a mileage expense.</summary>
    public decimal? Miles { get; set; }

    /// <summary>Dollars per mile the pay amount was worked out at (mileage only).</summary>
    [Column(TypeName = "numeric(8,5)")]
    public decimal? PayRatePerMile { get; set; }

    /// <summary>Dollars per mile the bill amount was worked out at (mileage only).</summary>
    [Column(TypeName = "numeric(8,5)")]
    public decimal? BillRatePerMile { get; set; }

    /// <summary>Where the trip started, as the clinician described it (mileage only).</summary>
    [MaxLength(MaxLengthValues.Place)]
    public string? FromText { get; set; }

    /// <summary>Where the trip ended (mileage only).</summary>
    [MaxLength(MaxLengthValues.Place)]
    public string? ToText { get; set; }

    /// <summary>True when the facility is charged for it.</summary>
    [Required]
    public bool IsBillable { get; set; }

    /// <summary>The expense this one replaces. Null for an ordinary expense.</summary>
    [Indexed]
    public Guid? AdjustsExpenseId { get; set; }

    /// <summary>A void correction removes the expense it adjusts and replaces it with nothing.</summary>
    [Required]
    public bool IsVoid { get; set; }

    [Required]
    [EnumConstraint(typeof(CorrectionStatusConstants))]
    public CorrectionStatusConstants CorrectionStatus { get; set; } = CorrectionStatusConstants.NotApplicable;

    /// <summary>Why the correction was made. Required on a correction.</summary>
    [MaxLength(MaxLengthValues.AdjustmentReason)]
    public string? AdjustmentReason { get; set; }

    // Navigation properties
    public virtual Expense? AdjustsExpense { get; set; }
    public virtual Timesheet Timesheet { get; set; }
    public virtual ICollection<ExpenseReceipt> ExpenseReceiptList { get; set; } = [];
}
