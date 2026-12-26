using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;

[ReadOnly(true)]
public class InvoiceLineModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid InvoiceLineId { get; internal set; }

    [Required]
    public int SortOrder { get; internal set; }

    [Required]
    [EnumDataType(typeof(InvoiceLineKindConstants))]
    public InvoiceLineKindConstants Kind { get; internal set; }

    public Guid? TimesheetId { get; internal set; }
    public Guid? ExpenseId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.InvoiceLine.MaxLengthValues.Description)]
    public string Description { get; internal set; } = string.Empty;

    [EnumDataType(typeof(RateTypeConstants))]
    public RateTypeConstants? RateType { get; internal set; }

    /// <summary>Hourly time. Negative on a credit, positive on a debit.</summary>
    [Required]
    public int Minutes { get; internal set; }

    /// <summary>Flat shifts or days. Negative on a credit.</summary>
    [Required]
    public decimal Units { get; internal set; }

    [Required]
    public decimal BillRate { get; internal set; }

    /// <summary>US dollars; negative for a credit.</summary>
    [Required]
    public decimal Amount { get; internal set; }
}

/// <summary>An invoice in a list.</summary>
[ReadOnly(true)]
public class InvoiceListModel : AbstractValidatableModel, IModel
{
    [Required]
    [Sortable(AppendLast = true, MappedField = nameof(DbEntity.Invoice.Id))]
    public Guid InvoiceId { get; internal set; }

    [Required]
    public Guid FacilityId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    [Sortable(MappedField = "Facility.Name")]
    public string FacilityName { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(InvoiceStatusConstants))]
    [Sortable]
    public InvoiceStatusConstants Status { get; internal set; }

    /// <summary>Null while a draft; assigned once, when the invoice is issued.</summary>
    [MaxLength(DbEntity.Invoice.MaxLengthValues.InvoiceNumber)]
    [Sortable]
    public string? InvoiceNumber { get; internal set; }

    [Required]
    [LocalDateRange]
    [Sortable]
    public LocalDate PeriodStart { get; internal set; }

    [Required]
    [LocalDateRange]
    [Sortable(IsDefault = true, IsDefaultAsc = false)]
    public LocalDate PeriodEnd { get; internal set; }

    [LocalDateTimeRange]
    [Sortable(MappedField = nameof(DbEntity.Invoice.IssuedTimestamp))]
    public LocalDateTime? IssuedUtc { get; internal set; }

    [LocalDateRange]
    [Sortable]
    public LocalDate? DueDate { get; internal set; }

    [Required]
    [Sortable]
    public decimal Total { get; internal set; }

    /// <summary>What has been received so far.</summary>
    [Required]
    [Sortable]
    public decimal PaidAmount { get; internal set; }

    /// <summary>The total less what has been received; zero once paid.</summary>
    [Required]
    public decimal AmountDue { get; internal set; }
}

/// <summary>An invoice with its lines. A strict superset of <see cref="InvoiceListModel"/>.</summary>
[ReadOnly(true)]
public class InvoiceModel : InvoiceListModel
{
    [MaxLength(DbEntity.Invoice.MaxLengthValues.Notes)]
    public string? Notes { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? PaidUtc { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? VoidedUtc { get; internal set; }

    [MaxLength(DbEntity.Invoice.MaxLengthValues.VoidReason)]
    public string? VoidReason { get; internal set; }

    [Required]
    public List<InvoiceLineModel> Lines { get; internal set; } = [];

    /// <summary>The card and ACH payment page, when the invoice was issued with one.</summary>
    [MaxLength(DbEntity.Invoice.MaxLengthValues.PaymentUrl)]
    public string? PaymentUrl { get; internal set; }

    /// <summary>When the invoice was last emailed to the facility.</summary>
    [LocalDateTimeRange]
    public LocalDateTime? SentUtc { get; internal set; }

    /// <summary>Every payment received, oldest first.</summary>
    [Required]
    public List<InvoicePaymentModel> Payments { get; internal set; } = [];
}

/// <summary>Money received against an invoice.</summary>
[ReadOnly(true)]
public class InvoicePaymentModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid InvoicePaymentId { get; internal set; }

    [Required]
    public decimal Amount { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate ReceivedDate { get; internal set; }

    [Required]
    [EnumDataType(typeof(InvoicePaymentMethodConstants))]
    public InvoicePaymentMethodConstants Method { get; internal set; }

    [Required]
    [EnumDataType(typeof(InvoicePaymentSourceConstants))]
    public InvoicePaymentSourceConstants Source { get; internal set; }

    [MaxLength(DbEntity.InvoicePayment.MaxLengthValues.Reference)]
    public string? Reference { get; internal set; }

    [Required]
    [MaxLength(DbEntity.InvoicePayment.MaxLengthValues.RecordedByName)]
    public string RecordedByName { get; internal set; } = string.Empty;
}

/// <summary>How an invoice is issued.</summary>
public class IssueInvoiceModel : IValidatableObject, IModel
{
    /// <summary>True emails the invoice, its PDF and the timesheet backups to the facility's billing contacts as it is issued.</summary>
    public bool EmailToBilling { get; set; } = true;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>A payment received by check, ACH, wire or card outside the payment page.</summary>
public class SaveInvoicePaymentModel : IValidatableObject, IModel
{
    [Required]
    [Range(0.01, 10_000_000)]
    public decimal Amount { get; set; }

    [Required]
    [LocalDateRange]
    public LocalDate ReceivedDate { get; set; }

    [Required]
    [EnumDataType(typeof(InvoicePaymentMethodConstants))]
    public InvoicePaymentMethodConstants Method { get; set; } = InvoicePaymentMethodConstants.Check;

    /// <summary>A check number, ACH trace or wire reference.</summary>
    [MaxLength(DbEntity.InvoicePayment.MaxLengthValues.Reference)]
    [AutoTrim]
    public string? Reference { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (Method == InvoicePaymentMethodConstants.Unknown)
            yield return new ValidationResult("Choose how it was paid.", [nameof(Method)]);
        if (decimal.Round(Amount, 2) != Amount)
            yield return new ValidationResult("An amount has at most two decimal places.", [nameof(Amount)]);
    }
}

/// <summary>Which invoices to export for the accounting system, by the date they were issued, and in which file format.</summary>
public class AccountingExportQueryModel : IValidatableObject, IModel
{
    [Required]
    [LocalDateRange]
    public LocalDate From { get; set; }

    [Required]
    [LocalDateRange]
    public LocalDate To { get; set; }

    [Required]
    [EnumDataType(typeof(AccountingExportFormatConstants))]
    public AccountingExportFormatConstants Format { get; set; } = AccountingExportFormatConstants.QuickBooksOnlineCsv;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (To < From)
            yield return new ValidationResult("The range ends before it starts.", [nameof(To)]);
        if (Format == AccountingExportFormatConstants.Unknown)
            yield return new ValidationResult("Choose a file format.", [nameof(Format)]);
    }
}

/// <summary>The accounting file, for download.</summary>
[ReadOnly(true)]
public class AccountingExportModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(ModelMaxLengthValues.Label)]
    public string FileName { get; internal set; } = string.Empty;

    [Required]
    public byte[] Content { get; internal set; } = [];

    /// <summary>How many invoices are in the file.</summary>
    [Required]
    public int InvoiceCount { get; internal set; }
}

/// <summary>One page of invoices. Search matches the invoice number and the facility name.</summary>
public class InvoiceQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    public Guid? FacilityId { get; set; }

    [EnumDataType(typeof(InvoiceStatusConstants))]
    public InvoiceStatusConstants? Status { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

public class CreateInvoiceDraftModel : IValidatableObject, IModel
{
    [Required]
    public Guid FacilityId { get; set; }

    /// <summary>Weeks that start on or after this date are included.</summary>
    [Required]
    [LocalDateRange]
    public LocalDate PeriodStart { get; set; }

    /// <summary>Weeks that start on or before this date are included.</summary>
    [Required]
    [LocalDateRange]
    public LocalDate PeriodEnd { get; set; }

    [MaxLength(DbEntity.Invoice.MaxLengthValues.Notes)]
    [AutoTrim]
    public string? Notes { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (PeriodEnd < PeriodStart)
            yield return new ValidationResult("The period ends before it starts.", [nameof(PeriodEnd)]);
    }
}

public class VoidInvoiceModel : IValidatableObject, IModel
{
    [Required]
    [MinLength(3)]
    [MaxLength(DbEntity.Invoice.MaxLengthValues.VoidReason)]
    [AutoTrim]
    public string Reason { get; set; } = string.Empty;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>The rendered invoice, for download.</summary>
[ReadOnly(true)]
public class InvoicePdfModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(ModelMaxLengthValues.Label)]
    public string FileName { get; internal set; } = string.Empty;

    [Required]
    public byte[] Content { get; internal set; } = [];
}
