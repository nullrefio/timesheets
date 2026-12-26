using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Report.Models;

/// <summary>One facility, clinician or account manager on the margin card.</summary>
[ReadOnly(true)]
public class ReportMarginRowModel : AbstractValidatableModel, IModel
{
    /// <summary>The facility, clinician or user. Null on the "Unassigned" account manager row.</summary>
    public Guid? Id { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    [Required]
    public decimal BilledAmount { get; internal set; }

    [Required]
    public decimal PayAmount { get; internal set; }

    [Required]
    public decimal MarginAmount { get; internal set; }

    /// <summary>Margin as a share of billed, 0 to 100 and beyond. Null when nothing was billed.</summary>
    public decimal? MarginPercent { get; internal set; }

    /// <summary>Margin per week, oldest first, one entry per <see cref="ReportSummaryModel.Weeks"/> row.</summary>
    [Required]
    public List<decimal> WeeklyMargin { get; internal set; } = [];
}

/// <summary>Margin three ways. Each list is sorted by margin amount, largest first.</summary>
[ReadOnly(true)]
public class ReportMarginModel : AbstractValidatableModel, IModel
{
    [Required]
    public List<ReportMarginRowModel> ByFacility { get; internal set; } = [];

    [Required]
    public List<ReportMarginRowModel> ByClinician { get; internal set; } = [];

    [Required]
    public List<ReportMarginRowModel> ByAccountManager { get; internal set; } = [];
}

/// <summary>One 30-day bucket of the cash forecast chart: what was collected (past buckets) or what is expected (future buckets).</summary>
[ReadOnly(true)]
public class ReportCashBucketModel : AbstractValidatableModel, IModel
{
    /// <summary>First day of the bucket, counted from today (negative for the past).</summary>
    [Required]
    public int StartDay { get; internal set; }

    /// <summary>Last day of the bucket, counted from today.</summary>
    [Required]
    public int EndDay { get; internal set; }

    /// <summary>Payments received in a past bucket. Zero in a future one.</summary>
    [Required]
    public decimal Collected { get; internal set; }

    /// <summary>The unpaid part of issued invoices, by due date plus the facility's usual days late.</summary>
    [Required]
    public decimal OpenInvoices { get; internal set; }

    [Required]
    public decimal ApprovedNotInvoiced { get; internal set; }

    /// <summary>Submitted time at its estimated bill value, weighted by the share of decided timesheets that were approved.</summary>
    [Required]
    public decimal SubmittedWeighted { get; internal set; }
}

/// <summary>Cash expected over the next 90 days and collected over the last 90.</summary>
[ReadOnly(true)]
public class ReportCashForecastModel : AbstractValidatableModel, IModel
{
    /// <summary>Three past buckets then three future ones, oldest first.</summary>
    [Required]
    public List<ReportCashBucketModel> Buckets { get; internal set; } = [];

    /// <summary>Approvals as a share of approvals plus rejections over all history, 0 to 1. 1 when nothing has been decided yet.</summary>
    [Required]
    public decimal ApprovalRate { get; internal set; }
}

/// <summary>Days sales outstanding over the trailing 90 days.</summary>
[ReadOnly(true)]
public class ReportDsoModel : AbstractValidatableModel, IModel
{
    /// <summary>Receivables outstanding today divided by what was invoiced in the last 90 days, times 90. Null when nothing was invoiced.</summary>
    public decimal? Days { get; internal set; }

    /// <summary>The same figure 90 days ago.</summary>
    public decimal? PreviousDays { get; internal set; }
}

/// <summary>Billable work stuck at one stage.</summary>
[ReadOnly(true)]
public class ReportRiskStageModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(ReportRiskStageConstants))]
    public ReportRiskStageConstants Stage { get; internal set; }

    [Required]
    public int Count { get; internal set; }

    /// <summary>Bill value. Timesheets not yet approved are valued at their regular rate, so it is an estimate.</summary>
    [Required]
    public decimal Amount { get; internal set; }
}

/// <summary>Money held up in each stage, and how much of it is waiting on facility approvers.</summary>
[ReadOnly(true)]
public class ReportRevenueAtRiskModel : AbstractValidatableModel, IModel
{
    [Required]
    public List<ReportRiskStageModel> Stages { get; internal set; } = [];

    /// <summary>Value of timesheets submitted over two days ago.</summary>
    [Required]
    public decimal WaitingOnApproversAmount { get; internal set; }

    /// <summary>Distinct approvers at the facilities those timesheets belong to.</summary>
    [Required]
    public int WaitingOnApproversCount { get; internal set; }
}

/// <summary>Median and 90th-percentile days for one step.</summary>
[ReadOnly(true)]
public class ReportCycleStepModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(ReportCycleStepConstants))]
    public ReportCycleStepConstants Step { get; internal set; }

    /// <summary>How many timesheets (or invoices, for the last step) the figures come from.</summary>
    [Required]
    public int Samples { get; internal set; }

    public decimal? MedianDays { get; internal set; }

    public decimal? P90Days { get; internal set; }
}

/// <summary>The median days from shift end to approval for the timesheets of one week.</summary>
[ReadOnly(true)]
public class ReportCycleWeekModel : AbstractValidatableModel, IModel
{
    [Required]
    [LocalDateRange]
    public LocalDate WeekStart { get; internal set; }

    /// <summary>Null for a week in which nothing was approved.</summary>
    public decimal? MedianDays { get; internal set; }
}

/// <summary>How long work takes to turn into cash.</summary>
[ReadOnly(true)]
public class ReportCycleTimeModel : AbstractValidatableModel, IModel
{
    [Required]
    public List<ReportCycleStepModel> Steps { get; internal set; } = [];

    /// <summary>Median days from shift end to approval, one entry per <see cref="ReportSummaryModel.Weeks"/> row, oldest first.</summary>
    [Required]
    public List<ReportCycleWeekModel> Weekly { get; internal set; } = [];
}

/// <summary>Premium-time share for one facility or clinician.</summary>
[ReadOnly(true)]
public class ReportOvertimeRowModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid Id { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    [Required]
    public int TotalMinutes { get; internal set; }

    [Required]
    public int OvertimeMinutes { get; internal set; }

    [Required]
    public int DoubleTimeMinutes { get; internal set; }

    /// <summary>Margin leaks found on the rate cards of this facility's active assignments. Always empty on a clinician row.</summary>
    [Required]
    public List<ReportOvertimeLeakConstants> Leaks { get; internal set; } = [];
}

[ReadOnly(true)]
public class ReportOvertimeExposureModel : AbstractValidatableModel, IModel
{
    /// <summary>Facilities with overtime, double time or a leak, largest premium share first.</summary>
    [Required]
    public List<ReportOvertimeRowModel> ByFacility { get; internal set; } = [];

    /// <summary>The ten clinicians with the largest premium share.</summary>
    [Required]
    public List<ReportOvertimeRowModel> ByClinician { get; internal set; } = [];
}

/// <summary>An active assignment that ends soon.</summary>
[ReadOnly(true)]
public class ReportRunwayItemModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid AssignmentId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.FirstName + DbEntity.Clinician.MaxLengthValues.LastName + 1)]
    public string ClinicianName { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string FacilityName { get; internal set; } = string.Empty;

    [Required]
    [LocalDateRange]
    public LocalDate EndDate { get; internal set; }

    [Required]
    public int DaysLeft { get; internal set; }

    /// <summary>Average billed per week over the last four weeks. Null without <c>BillRateView</c>.</summary>
    public decimal? WeeklyBilled { get; internal set; }

    /// <summary>Run rate times the weeks left. Null without <c>BillRateView</c>.</summary>
    public decimal? RevenueAtStake { get; internal set; }

    /// <summary>Where the placement was imported from, when it was.</summary>
    [MaxLength(DbEntity.Assignment.MaxLengthValues.ExternalSource)]
    public string? ExternalSource { get; internal set; }

    [MaxLength(DbEntity.Assignment.MaxLengthValues.ExternalReference)]
    public string? ExternalReference { get; internal set; }
}

/// <summary>A credential that has expired or expires within 30 days.</summary>
[ReadOnly(true)]
public class ReportExpiringCredentialModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid ClinicianId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.FirstName + DbEntity.Clinician.MaxLengthValues.LastName + 1)]
    public string ClinicianName { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.CredentialType.MaxLengthValues.Name)]
    public string CredentialType { get; internal set; } = string.Empty;

    [Required]
    [LocalDateRange]
    public LocalDate ExpiresDate { get; internal set; }

    /// <summary>Negative when it has already expired.</summary>
    [Required]
    public int DaysLeft { get; internal set; }
}

[ReadOnly(true)]
public class ReportExpiringCredentialsModel : AbstractValidatableModel, IModel
{
    [Required]
    public int Count { get; internal set; }

    [Required]
    public int ExpiredCount { get; internal set; }

    /// <summary>The first ten, soonest first.</summary>
    [Required]
    public List<ReportExpiringCredentialModel> Items { get; internal set; } = [];
}

/// <summary>Open anomaly flags of one kind.</summary>
[ReadOnly(true)]
public class ReportFlagCountModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(TimesheetFlagKindConstants))]
    public TimesheetFlagKindConstants Kind { get; internal set; }

    [Required]
    public int Count { get; internal set; }

    [Required]
    [EnumDataType(typeof(FlagSeverityConstants))]
    public FlagSeverityConstants Severity { get; internal set; }
}
