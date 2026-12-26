using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;

/// <summary>One shift behind a time line, as the facility-local clock showed it.</summary>
[ReadOnly(true)]
public class InvoiceLineSourceShiftModel : AbstractValidatableModel, IModel
{
    [Required]
    [LocalDateTimeRange]
    public LocalDateTime Start { get; internal set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime End { get; internal set; }

    [Required]
    public int UnpaidBreakMinutes { get; internal set; }

    [Required]
    public int PaidMinutes { get; internal set; }

    [Required]
    [EnumDataType(typeof(ShiftTypeConstants))]
    public ShiftTypeConstants ShiftType { get; internal set; }

    [MaxLength(DbEntity.ShiftEntry.MaxLengthValues.Unit)]
    public string? Unit { get; internal set; }

    /// <summary>True when this entry replaced an earlier one through an approved correction.</summary>
    [Required]
    public bool IsCorrection { get; internal set; }
}

/// <summary>The rate card line that priced a time line.</summary>
[ReadOnly(true)]
public class InvoiceLineSourceRateModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(RateTypeConstants))]
    public RateTypeConstants RateType { get; internal set; }

    /// <summary>The card's name, when it has one.</summary>
    [MaxLength(DbEntity.RateCard.MaxLengthValues.Name)]
    public string? RateCardName { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate EffectiveFrom { get; internal set; }

    [LocalDateRange]
    public LocalDate? EffectiveTo { get; internal set; }

    /// <summary>What the card bills now. The line's own rate (which it was issued with) is on the line; if they differ the card was edited afterwards.</summary>
    [Required]
    public decimal CardBillRate { get; internal set; }
}

/// <summary>Who approved the timesheet and what they signed. Null fields mean it has not happened.</summary>
[ReadOnly(true)]
public class InvoiceLineSourceApprovalModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.TimesheetAttestation.MaxLengthValues.TypedName)]
    public string ClinicianSignedName { get; internal set; } = string.Empty;

    [LocalDateTimeRange]
    public LocalDateTime? ClinicianSignedUtc { get; internal set; }

    [MaxLength(DbEntity.ApprovalEvent.MaxLengthValues.ActorName)]
    public string? ApprovedByName { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? ApprovedUtc { get; internal set; }

    /// <summary>True when the approver acted from the emailed link rather than a signed-in session.</summary>
    [Required]
    public bool ApprovedViaLink { get; internal set; }

    /// <summary>The name the approver typed to sign, when the facility asks approvers to sign.</summary>
    [MaxLength(DbEntity.TimesheetAttestation.MaxLengthValues.TypedName)]
    public string? ApproverSignedName { get; internal set; }

    /// <summary>The address the approval came from. Only staff who may see the audit trail are given it.</summary>
    [MaxLength(DbEntity.TimesheetAttestation.MaxLengthValues.IpAddress)]
    public string? ApproverIpAddress { get; internal set; }
}

/// <summary>An expense line's source.</summary>
[ReadOnly(true)]
public class InvoiceLineSourceExpenseModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(ExpenseTypeConstants))]
    public ExpenseTypeConstants ExpenseType { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate ExpenseDate { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Expense.MaxLengthValues.Description)]
    public string Description { get; internal set; } = string.Empty;

    [Required]
    public decimal BillAmount { get; internal set; }

    /// <summary>Number of receipts attached.</summary>
    [Required]
    public int ReceiptCount { get; internal set; }
}

/// <summary>Where an invoice line came from: the timesheet, the shifts, the rate, the rule and who approved it.</summary>
[ReadOnly(true)]
public class InvoiceLineSourceModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid InvoiceId { get; internal set; }

    [Required]
    public Guid InvoiceLineId { get; internal set; }

    [Required]
    [EnumDataType(typeof(InvoiceLineKindConstants))]
    public InvoiceLineKindConstants Kind { get; internal set; }

    [Required]
    [MaxLength(DbEntity.InvoiceLine.MaxLengthValues.Description)]
    public string Description { get; internal set; } = string.Empty;

    [Required]
    public decimal Amount { get; internal set; }

    /// <summary>Null when the line does not belong to a timesheet.</summary>
    public Guid? TimesheetId { get; internal set; }

    public Guid? AssignmentId { get; internal set; }

    [MaxLength(ModelMaxLengthValues.Label)]
    public string? ClinicianName { get; internal set; }

    [MaxLength(ModelMaxLengthValues.Label)]
    public string? FacilityName { get; internal set; }

    [LocalDateRange]
    public LocalDate? WeekStart { get; internal set; }

    /// <summary>The overtime rule of the assignment, with a sentence saying what it means.</summary>
    [EnumDataType(typeof(OvertimeRuleConstants))]
    public OvertimeRuleConstants? OvertimeRule { get; internal set; }

    [MaxLength(500)]
    public string? OvertimeRuleDescription { get; internal set; }

    /// <summary>A sentence explaining how a premium line (overtime, holiday, on call) arose from the rule. Null for plain regular time.</summary>
    [MaxLength(500)]
    public string? RuleApplied { get; internal set; }

    public InvoiceLineSourceRateModel? Rate { get; internal set; }

    [Required]
    public List<InvoiceLineSourceShiftModel> Shifts { get; internal set; } = [];

    public InvoiceLineSourceExpenseModel? Expense { get; internal set; }

    public InvoiceLineSourceApprovalModel? Approval { get; internal set; }

    /// <summary>Said when the line is a correction against an earlier invoice, or the sources have since been removed.</summary>
    [MaxLength(500)]
    public string? Note { get; internal set; }
}
