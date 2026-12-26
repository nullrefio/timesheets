using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Models;

[ReadOnly(true)]
public class PayrollBatchLineModel : AbstractValidatableModel, IModel
{
    [Required]
    [Sortable(AppendLast = true, MappedField = nameof(DbEntity.PayrollBatchLine.Id))]
    public Guid PayrollBatchLineId { get; internal set; }

    [Required]
    [Sortable(IsDefault = true)]
    public int SortOrder { get; internal set; }

    [Required]
    [EnumDataType(typeof(PayrollLineKindConstants))]
    public PayrollLineKindConstants Kind { get; internal set; }

    public Guid? TimesheetId { get; internal set; }
    public Guid? ExpenseId { get; internal set; }

    [Required]
    public Guid ClinicianId { get; internal set; }

    [Required]
    [MaxLength(ModelMaxLengthValues.PersonName)]
    public string ClinicianName { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.PayrollBatchLine.MaxLengthValues.Description)]
    public string Description { get; internal set; } = string.Empty;

    [EnumDataType(typeof(RateTypeConstants))]
    public RateTypeConstants? RateType { get; internal set; }

    /// <summary>Negative on a credit.</summary>
    [Required]
    public int Minutes { get; internal set; }

    [Required]
    public decimal Units { get; internal set; }

    [Required]
    public decimal PayRate { get; internal set; }

    /// <summary>Gross US dollars; negative on a credit.</summary>
    [Required]
    public decimal Amount { get; internal set; }

    /// <summary>True for an allowance (meals, housing, per diem): the export maps it to a non-taxable earnings code.</summary>
    [Required]
    public bool NonTaxable { get; internal set; }
}

/// <summary>A payroll batch in a list.</summary>
[ReadOnly(true)]
public class PayrollBatchListModel : AbstractValidatableModel, IModel
{
    [Required]
    [Sortable(AppendLast = true, MappedField = nameof(DbEntity.PayrollBatch.Id))]
    public Guid PayrollBatchId { get; internal set; }

    [Required]
    [LocalDateRange]
    [Sortable]
    public LocalDate PeriodStart { get; internal set; }

    [Required]
    [LocalDateRange]
    [Sortable(IsDefault = true, IsDefaultAsc = false)]
    public LocalDate PeriodEnd { get; internal set; }

    [LocalDateRange]
    [Sortable]
    public LocalDate? PayDate { get; internal set; }

    [Required]
    [EnumDataType(typeof(PayrollBatchStatusConstants))]
    [Sortable]
    public PayrollBatchStatusConstants Status { get; internal set; }

    [LocalDateTimeRange]
    [Sortable(MappedField = nameof(DbEntity.PayrollBatch.ExportedTimestamp))]
    public LocalDateTime? ExportedUtc { get; internal set; }

    [MaxLength(DbEntity.PayrollBatch.MaxLengthValues.ExportFileName)]
    public string? ExportFileName { get; internal set; }

    [Required]
    public int ClinicianCount { get; internal set; }

    /// <summary>Gross pay across all lines.</summary>
    [Required]
    public decimal TotalAmount { get; internal set; }

    /// <summary>Paid minutes across all lines (credit and debit lines for corrections can make this smaller).</summary>
    [Required]
    public int TotalMinutes { get; internal set; }

    [Required]
    public int LineCount { get; internal set; }

    /// <summary>Gross pay for W-2 clinicians; with <see cref="Contractor1099Amount"/> it adds up to <see cref="TotalAmount"/>.</summary>
    [Required]
    public decimal W2Amount { get; internal set; }

    /// <summary>Gross pay for 1099 contractors.</summary>
    [Required]
    public decimal Contractor1099Amount { get; internal set; }
}

/// <summary>A batch. A strict superset of <see cref="PayrollBatchListModel"/>; its lines are read a page at a time (<c>GET payroll-batch/{id}/line</c>).</summary>
[ReadOnly(true)]
public class PayrollBatchModel : PayrollBatchListModel
{
    [MaxLength(DbEntity.PayrollBatch.MaxLengthValues.Notes)]
    public string? Notes { get; internal set; }
}

/// <summary>One page of a batch's lines, in the order the export writes them.</summary>
public class PayrollBatchLineQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

public class PayrollBatchQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    [EnumDataType(typeof(PayrollBatchStatusConstants))]
    public PayrollBatchStatusConstants? Status { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

public class CreatePayrollBatchModel : IValidatableObject, IModel
{
    /// <summary>Weeks that start on or after this date are included.</summary>
    [Required]
    [LocalDateRange]
    public LocalDate PeriodStart { get; set; }

    /// <summary>Weeks that start on or before this date are included.</summary>
    [Required]
    [LocalDateRange]
    public LocalDate PeriodEnd { get; set; }

    [LocalDateRange]
    public LocalDate? PayDate { get; set; }

    [MaxLength(DbEntity.PayrollBatch.MaxLengthValues.Notes)]
    [AutoTrim]
    public string? Notes { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (PeriodEnd < PeriodStart)
            yield return new ValidationResult("The period ends before it starts.", [nameof(PeriodEnd)]);
    }
}

/// <summary>A way of writing a batch for a payroll provider.</summary>
[ReadOnly(true)]
public class PayrollLayoutModel : AbstractValidatableModel, IModel
{
    private const int DescriptionMax = 500;

    [Required]
    [MaxLength(ModelMaxLengthValues.Label)]
    public string Key { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(ModelMaxLengthValues.Label)]
    public string DisplayName { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DescriptionMax)]
    public string Description { get; internal set; } = string.Empty;

    /// <summary>The clinicians the layout covers; Unknown means everyone.</summary>
    [Required]
    [EnumDataType(typeof(WorkerTypeConstants))]
    public WorkerTypeConstants WorkerType { get; internal set; }
}

[ReadOnly(true)]
public class PayrollPreviewRowModel : AbstractValidatableModel, IModel
{
    [Required]
    public List<string> Cells { get; internal set; } = [];
}

/// <summary>The first rows of a file exactly as it would be written, and anything that stops it being exported.</summary>
[ReadOnly(true)]
public class PayrollExportPreviewModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(ModelMaxLengthValues.Label)]
    public string Layout { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(ModelMaxLengthValues.Label)]
    public string FileName { get; internal set; } = string.Empty;

    [Required]
    public List<string> Columns { get; internal set; } = [];

    [Required]
    public List<PayrollPreviewRowModel> Rows { get; internal set; } = [];

    /// <summary>Rows in the whole file; <see cref="Rows"/> holds at most the first twenty.</summary>
    [Required]
    public int TotalRows { get; internal set; }

    /// <summary>Why the file cannot be produced. Empty when it can.</summary>
    [Required]
    public List<string> Problems { get; internal set; } = [];

    /// <summary>Things worth a look that do not stop the file.</summary>
    [Required]
    public List<string> Warnings { get; internal set; } = [];
}

/// <summary>A payroll file, for download.</summary>
[ReadOnly(true)]
public class PayrollCsvModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(ModelMaxLengthValues.Label)]
    public string FileName { get; internal set; } = string.Empty;

    [Required]
    public byte[] Content { get; internal set; } = [];
}
