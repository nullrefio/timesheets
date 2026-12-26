using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Models;

/// <summary>A receipt's details; the file itself is fetched separately.</summary>
[ReadOnly(true)]
public class ReceiptModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid ReceiptId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.ExpenseReceipt.MaxLengthValues.FileName)]
    public string FileName { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.ExpenseReceipt.MaxLengthValues.ContentType)]
    public string ContentType { get; internal set; } = string.Empty;

    [Required]
    public int SizeBytes { get; internal set; }
}

/// <summary>A receipt's file, for download.</summary>
[ReadOnly(true)]
public class ReceiptContentModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.ExpenseReceipt.MaxLengthValues.FileName)]
    public string FileName { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.ExpenseReceipt.MaxLengthValues.ContentType)]
    public string ContentType { get; internal set; } = string.Empty;

    [Required]
    public byte[] Content { get; internal set; } = [];
}

/// <summary>An out-of-pocket cost on a timesheet, optionally passed through to the facility.</summary>
[ReadOnly(true)]
public class ExpenseModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid ExpenseId { get; internal set; }

    [Required]
    public Guid TimesheetId { get; internal set; }

    [Required]
    [EnumDataType(typeof(ExpenseTypeConstants))]
    public ExpenseTypeConstants ExpenseType { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate ExpenseDate { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Expense.MaxLengthValues.Description)]
    public string Description { get; internal set; } = string.Empty;

    /// <summary>What the clinician is reimbursed, US dollars, two decimal places. For mileage the server works it out from the miles.</summary>
    [Required]
    public decimal Amount { get; internal set; }

    /// <summary>What the facility is charged when <see cref="IsBillable"/>. Null unless the caller may see bill amounts.</summary>
    public decimal? BillAmount { get; internal set; }

    /// <summary>Set for mileage.</summary>
    public decimal? Miles { get; internal set; }

    /// <summary>Dollars per mile the amount was worked out at (mileage only), so the row can show "142 mi x $0.725".</summary>
    public decimal? RatePerMile { get; internal set; }

    /// <summary>Dollars per mile the facility is billed at (mileage only). Null unless the caller may see bill amounts.</summary>
    public decimal? BillRatePerMile { get; internal set; }

    [MaxLength(DbEntity.Expense.MaxLengthValues.Place)]
    public string? FromText { get; internal set; }

    [MaxLength(DbEntity.Expense.MaxLengthValues.Place)]
    public string? ToText { get; internal set; }

    /// <summary>True when the cost is passed through to the facility on the invoice (with the facility's markup, if it has one).</summary>
    [Required]
    public bool IsBillable { get; internal set; }

    /// <summary>The expense this correction replaces. Null for an ordinary expense.</summary>
    public Guid? AdjustsExpenseId { get; internal set; }

    [Required]
    public bool IsVoid { get; internal set; }

    [Required]
    [EnumDataType(typeof(CorrectionStatusConstants))]
    public CorrectionStatusConstants CorrectionStatus { get; internal set; }

    [MaxLength(DbEntity.Expense.MaxLengthValues.AdjustmentReason)]
    public string? AdjustmentReason { get; internal set; }

    /// <summary>True when this row counts toward pay and billing now (not void, not a waiting or rejected correction, not replaced).</summary>
    [Required]
    public bool IsEffective { get; internal set; }

    /// <summary>The amount above which this expense needs a receipt; null when it never does (mileage).</summary>
    public decimal? ReceiptRequiredOver { get; internal set; }

    /// <summary>True when a receipt is required and none is attached. Submitting is blocked while any expense has this.</summary>
    [Required]
    public bool NeedsReceipt { get; internal set; }

    [Required]
    public List<ReceiptModel> Receipts { get; internal set; } = [];
}

/// <summary>The per-mile rate a mileage expense dated <see cref="ExpenseDate"/> would be paid at, so the form can show miles times rate before saving.</summary>
[ReadOnly(true)]
public class MileageQuoteModel : AbstractValidatableModel, IModel
{
    [Required]
    [LocalDateRange]
    public LocalDate ExpenseDate { get; internal set; }

    /// <summary>Dollars per mile.</summary>
    [Required]
    public decimal RatePerMile { get; internal set; }
}

public class SaveExpenseModel : IValidatableObject, IModel
{
    [Required]
    [EnumDataType(typeof(ExpenseTypeConstants))]
    public ExpenseTypeConstants ExpenseType { get; set; } = ExpenseTypeConstants.Other;

    [Required]
    [LocalDateRange]
    public LocalDate ExpenseDate { get; set; }

    [Required]
    [MaxLength(DbEntity.Expense.MaxLengthValues.Description)]
    [AutoTrim]
    public string Description { get; set; } = string.Empty;

    /// <summary>The amount paid back. Required for everything except mileage, whose amount is worked out from the miles and the rate.</summary>
    [Range(0.01, 100000)]
    public decimal? Amount { get; set; }

    /// <summary>Required for mileage, and only for mileage.</summary>
    [Range(0.1, 5000)]
    public decimal? Miles { get; set; }

    /// <summary>Where the trip started (mileage only).</summary>
    [MaxLength(DbEntity.Expense.MaxLengthValues.Place)]
    [AutoTrim]
    public string? FromText { get; set; }

    /// <summary>Where the trip ended (mileage only).</summary>
    [MaxLength(DbEntity.Expense.MaxLengthValues.Place)]
    [AutoTrim]
    public string? ToText { get; set; }

    public bool IsBillable { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => ValidateExpense();

    /// <summary>The expense's own cross-field rules; a correction request reuses them.</summary>
    protected IEnumerable<ValidationResult> ValidateExpense()
    {
        if (ExpenseType == ExpenseTypeConstants.Unknown)
            yield return new ValidationResult("Choose an expense type.", [nameof(ExpenseType)]);

        if (Amount is { } amount && decimal.Round(amount, 2) != amount)
            yield return new ValidationResult("An amount has at most two decimal places.", [nameof(Amount)]);

        if (Miles is { } miles && decimal.Round(miles, 1) != miles)
            yield return new ValidationResult("Miles have at most one decimal place.", [nameof(Miles)]);

        if (ExpenseType == ExpenseTypeConstants.Mileage)
        {
            if (Miles is null)
                yield return new ValidationResult("Mileage needs the miles driven.", [nameof(Miles)]);
            if (Amount is not null)
                yield return new ValidationResult("The amount for mileage is worked out from the miles and the mileage rate; leave it out.", [nameof(Amount)]);
        }
        else
        {
            if (Miles is not null)
                yield return new ValidationResult("Only mileage has miles.", [nameof(Miles)]);
            if (Amount is null && ExpenseType != ExpenseTypeConstants.Unknown)
                yield return new ValidationResult("Enter the amount.", [nameof(Amount)]);
            if (!string.IsNullOrEmpty(FromText) || !string.IsNullOrEmpty(ToText))
                yield return new ValidationResult("Only mileage has a from and to.", [nameof(FromText)]);
        }
    }
}

public class AddReceiptModel : IValidatableObject, IModel
{
    public const int MaxBytes = 5 * 1024 * 1024;

    [Required]
    [MaxLength(DbEntity.ExpenseReceipt.MaxLengthValues.FileName)]
    [AutoTrim]
    public string FileName { get; set; } = string.Empty;

    /// <summary>The declared type; the service checks it against the file's own signature.</summary>
    [Required]
    [MaxLength(DbEntity.ExpenseReceipt.MaxLengthValues.ContentType)]
    [AutoTrim]
    public string ContentType { get; set; } = string.Empty;

    [Required]
    [MinLength(1)]
    [MaxLength(MaxBytes)]
    public byte[] Content { get; set; } = [];

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
