using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Report.Models;

/// <summary>How far back the summary reaches.</summary>
public class ReportSummaryFilterModel : IValidatableObject, IModel
{
    public const int MaxWeeks = 104;

    /// <summary>The number of weeks to report, ending with the current week. 12 when omitted.</summary>
    [Range(1, MaxWeeks)]
    public int Weeks { get; set; } = 12;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>One calendar week, Monday to Sunday, summed over every facility. Amounts are null when the caller's role cannot see that side.</summary>
[ReadOnly(true)]
public class ReportWeekModel : AbstractValidatableModel, IModel
{
    /// <summary>The Monday of the week. A facility whose week starts on another day lands in the Monday-based week holding most of its days.</summary>
    [Required]
    [LocalDateRange]
    public LocalDate WeekStart { get; internal set; }

    /// <summary>Regular, holiday and flat-rate minutes.</summary>
    [Required]
    public int RegularMinutes { get; internal set; }

    [Required]
    public int OvertimeMinutes { get; internal set; }

    [Required]
    public int DoubleTimeMinutes { get; internal set; }

    /// <summary>On-call and call-back minutes.</summary>
    [Required]
    public int OnCallCallBackMinutes { get; internal set; }

    /// <summary>Null without <c>BillRateView</c>.</summary>
    public decimal? BilledAmount { get; internal set; }

    /// <summary>Null without <c>PayRateView</c>.</summary>
    public decimal? PayAmount { get; internal set; }

    /// <summary>Timesheets that started in the week, in any status.</summary>
    [Required]
    public int TimesheetCount { get; internal set; }
}

/// <summary>Timesheets in one status over the whole period.</summary>
[ReadOnly(true)]
public class ReportStatusTotalModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(TimesheetStatusConstants))]
    public TimesheetStatusConstants Status { get; internal set; }

    [Required]
    public int Count { get; internal set; }

    /// <summary>Calculated bill amount; only approved and invoiced timesheets have one. Null without <c>BillRateView</c>.</summary>
    public decimal? BilledAmount { get; internal set; }
}

/// <summary>One facility over the period.</summary>
[ReadOnly(true)]
public class ReportFacilityModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid FacilityId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.Facility.MaxLengthValues.City)]
    public string? City { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.State)]
    public string? State { get; internal set; }

    [Required]
    public int PaymentTermsDays { get; internal set; }

    /// <summary>Clinicians with an active assignment here.</summary>
    [Required]
    public int ActiveClinicians { get; internal set; }

    /// <summary>Paid minutes of every rate type in the period.</summary>
    [Required]
    public int Minutes { get; internal set; }

    public decimal? BilledAmount { get; internal set; }

    public decimal? PayAmount { get; internal set; }

    /// <summary>Submitted timesheets waiting for approval, whatever week they are for.</summary>
    [Required]
    public int SubmittedCount { get; internal set; }

    /// <summary>Issued, unpaid invoices. Null without <c>BillRateView</c>.</summary>
    public decimal? ReceivableAmount { get; internal set; }

    /// <summary>Billed amount per week, oldest first, one entry per <see cref="ReportSummaryModel.Weeks"/> row. Null without <c>BillRateView</c>.</summary>
    public List<decimal>? WeeklyBilled { get; internal set; }

    /// <summary>Days sales outstanding for this facility over the trailing 90 days. Null without <c>BillRateView</c>, or when nothing was invoiced.</summary>
    public decimal? DsoDays { get; internal set; }
}

/// <summary>An amount and how many invoices make it up.</summary>
[ReadOnly(true)]
public class ReportAmountCountModel : AbstractValidatableModel, IModel
{
    [Required]
    public decimal Amount { get; internal set; }

    [Required]
    public int Count { get; internal set; }
}

/// <summary>Issued, unpaid invoices by how soon they fall due, plus what was collected.</summary>
[ReadOnly(true)]
public class ReportReceivablesModel : AbstractValidatableModel, IModel
{
    /// <summary>Due today through seven days from now.</summary>
    [Required]
    public ReportAmountCountModel DueIn7 { get; internal set; } = new();

    [Required]
    public ReportAmountCountModel DueIn8To30 { get; internal set; } = new();

    /// <summary>Due 31 or more days from now.</summary>
    [Required]
    public ReportAmountCountModel DueIn31To60 { get; internal set; } = new();

    /// <summary>Due date already passed.</summary>
    [Required]
    public ReportAmountCountModel Overdue { get; internal set; } = new();

    /// <summary>Paid invoices whose payment was recorded inside the period.</summary>
    [Required]
    public decimal CollectedAmount { get; internal set; }
}

/// <summary>Pay over the period split by how the clinician is engaged.</summary>
[ReadOnly(true)]
public class ReportPayByWorkerTypeModel : AbstractValidatableModel, IModel
{
    [Required]
    public decimal W2Amount { get; internal set; }

    [Required]
    public decimal Contractor1099Amount { get; internal set; }
}

/// <summary>One thing that needs a person's attention.</summary>
[ReadOnly(true)]
public class ReportAttentionModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(ReportAttentionKindConstants))]
    public ReportAttentionKindConstants Kind { get; internal set; }

    /// <summary>How many things the row stands for; 1 for a draft invoice.</summary>
    [Required]
    public int Count { get; internal set; }

    public Guid? FacilityId { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string? FacilityName { get; internal set; }

    /// <summary>Set on a draft invoice row.</summary>
    public Guid? InvoiceId { get; internal set; }

    /// <summary>Set on a draft invoice row. Null without <c>BillRateView</c>.</summary>
    public decimal? Amount { get; internal set; }
}

/// <summary>Everything the staff overview shows, aggregated on the server.</summary>
[ReadOnly(true)]
public class ReportSummaryModel : AbstractValidatableModel, IModel
{
    /// <summary>Monday of the first week.</summary>
    [Required]
    [LocalDateRange]
    public LocalDate PeriodStart { get; internal set; }

    /// <summary>Sunday of the current week.</summary>
    [Required]
    [LocalDateRange]
    public LocalDate PeriodEnd { get; internal set; }

    /// <summary>Oldest first; always as many rows as requested, empty weeks included.</summary>
    [Required]
    public List<ReportWeekModel> Weeks { get; internal set; } = [];

    /// <summary>One row for every status, zero counts included.</summary>
    [Required]
    public List<ReportStatusTotalModel> StatusTotals { get; internal set; } = [];

    /// <summary>Every active facility, busiest first.</summary>
    [Required]
    public List<ReportFacilityModel> Facilities { get; internal set; } = [];

    /// <summary>Null without <c>BillRateView</c>.</summary>
    public ReportReceivablesModel? Receivables { get; internal set; }

    /// <summary>Null without <c>PayRateView</c>.</summary>
    public ReportPayByWorkerTypeModel? PayByWorkerType { get; internal set; }

    [Required]
    public List<ReportAttentionModel> Attention { get; internal set; } = [];

    /// <summary>Margin by facility, clinician and account manager over the period. Null without both <c>BillRateView</c> and <c>PayRateView</c>.</summary>
    public ReportMarginModel? Margin { get; internal set; }

    /// <summary>Cash collected over the last 90 days and expected over the next 90. Null without <c>BillRateView</c>.</summary>
    public ReportCashForecastModel? CashForecast { get; internal set; }

    /// <summary>Null without <c>BillRateView</c>.</summary>
    public ReportDsoModel? Dso { get; internal set; }

    /// <summary>Null without <c>BillRateView</c>.</summary>
    public ReportRevenueAtRiskModel? RevenueAtRisk { get; internal set; }

    [Required]
    public ReportCycleTimeModel CycleTime { get; internal set; } = new();

    [Required]
    public ReportOvertimeExposureModel OvertimeExposure { get; internal set; } = new();

    /// <summary>Active assignments ending within 60 days, soonest first.</summary>
    [Required]
    public List<ReportRunwayItemModel> Runway { get; internal set; } = [];

    /// <summary>Null without <c>ClinicianView</c>.</summary>
    public ReportExpiringCredentialsModel? CredentialsExpiring { get; internal set; }

    /// <summary>Open (unacknowledged) anomaly flags on timesheets not yet invoiced, by kind.</summary>
    [Required]
    public List<ReportFlagCountModel> Flags { get; internal set; } = [];
}
