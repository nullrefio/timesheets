using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Earnings.Models;

/// <summary>One timesheet's week on the clinician's earnings page.</summary>
[ReadOnly(true)]
public class EarningsWeekModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid TimesheetId { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate WeekStart { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string FacilityName { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(TimesheetStatusConstants))]
    public TimesheetStatusConstants Status { get; internal set; }

    /// <summary>Paid minutes of time worked (stipends are money without minutes and are not counted).</summary>
    [Required]
    public int Minutes { get; internal set; }

    /// <summary>Gross pay for the week. Null when it cannot be worked out yet (a rate is missing from the assignment's rate card).</summary>
    public decimal? Gross { get; internal set; }

    /// <summary>True when <see cref="Gross"/> is what the pay rules give for the week as it stands, because the week is not approved yet.</summary>
    [Required]
    public bool IsProjection { get; internal set; }
}

/// <summary>Gross pay for one kind of pay over the year.</summary>
[ReadOnly(true)]
public class EarningsRateModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(RateTypeConstants))]
    public RateTypeConstants RateType { get; internal set; }

    /// <summary>True for the meals and housing stipends and per diem.</summary>
    [Required]
    public bool IsStipend { get; internal set; }

    [Required]
    public int Minutes { get; internal set; }

    [Required]
    public decimal Amount { get; internal set; }
}

/// <summary>The most recent payroll batch that was sent to the payroll provider with this clinician in it.</summary>
[ReadOnly(true)]
public class EarningsLastPayModel : AbstractValidatableModel, IModel
{
    /// <summary>The batch's pay date, or the day it was exported when it has none.</summary>
    [Required]
    [LocalDateRange]
    public LocalDate PayDate { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate PeriodStart { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate PeriodEnd { get; internal set; }

    /// <summary>Gross pay for time and adjustments in the batch.</summary>
    [Required]
    public decimal Gross { get; internal set; }

    /// <summary>Expense reimbursements in the batch. Not wages.</summary>
    [Required]
    public decimal Reimbursements { get; internal set; }
}

/// <summary>What the signed-in clinician has earned, gross, and when they are next paid. Pay figures only; bill rates are never in it.</summary>
[ReadOnly(true)]
public class EarningsModel : AbstractValidatableModel, IModel
{
    /// <summary>This week across the clinician's assignments, or null when there is no timesheet for this week yet.</summary>
    public EarningsWeekModel? ThisWeek { get; internal set; }

    public EarningsLastPayModel? LastPay { get; internal set; }

    /// <summary>The next pay date from the agency's pay schedule, or null when it has not entered one.</summary>
    [LocalDateRange]
    public LocalDate? NextPayDate { get; internal set; }

    [Required]
    [EnumDataType(typeof(PayFrequencyConstants))]
    public PayFrequencyConstants PayFrequency { get; internal set; }

    [Required]
    public int Year { get; internal set; }

    /// <summary>Gross pay from approved weeks that began this year.</summary>
    [Required]
    public decimal YearToDateGross { get; internal set; }

    /// <summary>Year to date by kind of pay, regular time first, stipends last. Kinds with nothing are left out.</summary>
    [Required]
    public List<EarningsRateModel> YearToDate { get; internal set; } = [];

    /// <summary>The last 26 weeks, newest first, one row per timesheet.</summary>
    [Required]
    public List<EarningsWeekModel> Weeks { get; internal set; } = [];
}
