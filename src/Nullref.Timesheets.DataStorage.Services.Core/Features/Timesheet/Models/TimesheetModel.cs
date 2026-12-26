using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Models;

using Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Models;

/// <summary>A timesheet in a list: who, where, which week, what state, how many paid minutes.</summary>
[ReadOnly(true)]
public class TimesheetListModel : AbstractValidatableModel, IModel
{
    [Required]
    [Sortable(AppendLast = true, MappedField = nameof(DbEntity.Timesheet.Id))]
    public Guid TimesheetId { get; internal set; }

    [Required]
    public Guid AssignmentId { get; internal set; }

    [Required]
    public Guid ClinicianId { get; internal set; }

    [Required]
    [MaxLength(ModelMaxLengthValues.PersonName)]
    [Sortable(MappedField = "Assignment.Clinician.LastName")]
    public string ClinicianName { get; internal set; } = string.Empty;

    [Required]
    public Guid FacilityId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    [Sortable(MappedField = "Assignment.Facility.Name")]
    public string FacilityName { get; internal set; } = string.Empty;

    [Required]
    [LocalDateRange]
    [Sortable(IsDefault = true, IsDefaultAsc = false)]
    public LocalDate WeekStart { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate WeekEnd { get; internal set; }

    [Required]
    [EnumDataType(typeof(TimesheetStatusConstants))]
    [Sortable]
    public TimesheetStatusConstants Status { get; internal set; }

    /// <summary>Paid minutes of the effective entries (pending corrections and replaced entries excluded).</summary>
    [Required]
    [Sortable(MappedField = nameof(DbEntity.Timesheet.PaidMinutes))]
    public int TotalPaidMinutes { get; internal set; }

    /// <summary>All expenses on the timesheet, billable or not (US dollars).</summary>
    [Required]
    public decimal ExpenseTotal { get; internal set; }

    /// <summary>Corrections waiting for an approver's decision.</summary>
    [Required]
    public int PendingCorrectionCount { get; internal set; }

    [LocalDateTimeRange]
    [Sortable(MappedField = nameof(DbEntity.Timesheet.SubmittedTimestamp))]
    public LocalDateTime? SubmittedUtc { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? ApprovedUtc { get; internal set; }

    /// <summary>How the clinician is engaged (W-2 or 1099).</summary>
    [Required]
    [EnumDataType(typeof(WorkerTypeConstants))]
    public WorkerTypeConstants WorkerType { get; internal set; }

    /// <summary>The assignment's title, e.g. "Locum RN"; the clinician's role on the board.</summary>
    [MaxLength(DbEntity.Assignment.MaxLengthValues.Title)]
    public string? AssignmentTitle { get; internal set; }

    /// <summary>
    /// Overtime and double-time minutes from the stored calculation. Only the list endpoint fills this in, and only an approved or
    /// invoiced timesheet has a calculation; otherwise 0.
    /// </summary>
    [Required]
    public int OvertimeMinutes { get; internal set; }

    /// <summary>
    /// What the stored calculation bills for the hours. Null until the timesheet is approved, and for a role without <c>BillRateView</c>.
    /// Only the list endpoint fills this in.
    /// </summary>
    [Sortable(MappedField = nameof(DbEntity.Timesheet.BillTotal))]
    public decimal? BillAmount { get; internal set; }

    /// <summary>How many times the clinician has submitted this timesheet; above 1 means it was resubmitted after a rejection. Only the list endpoint fills this in.</summary>
    [Required]
    public int SubmissionCount { get; internal set; }

    /// <summary>True when the facility asks approvers to type their full name to approve, so a screen knows to ask for it.</summary>
    [Required]
    public bool ApproverAttestationRequired { get; internal set; }

    /// <summary>Flags nobody has acknowledged yet (hours, rest, overlap, punches, expenses). Only approvers and staff are shown them.</summary>
    [Required]
    public int OpenFlagCount { get; internal set; }

    /// <summary>The most serious unacknowledged flag. Null when there is none.</summary>
    [EnumDataType(typeof(FlagSeverityConstants))]
    public FlagSeverityConstants? TopFlagSeverity { get; internal set; }
}

/// <summary>A timesheet with its entries. A strict superset of <see cref="TimesheetListModel"/>.</summary>
[ReadOnly(true)]
public class TimesheetModel : TimesheetListModel
{
    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.TimeZoneId)]
    public string TimeZoneId { get; internal set; } = string.Empty;

    /// <summary>True when the clinician may still add, change or delete entries.</summary>
    [Required]
    public bool IsEditable { get; internal set; }

    /// <summary>Every entry including corrections, in start order.</summary>
    [Required]
    public List<ShiftEntryModel> Entries { get; internal set; } = [];

    /// <summary>The unpaid break a new row in the week grid starts with: the facility's usual.</summary>
    [Required]
    public int DefaultBreakMinutes { get; internal set; }

    /// <summary>The clinician's most recent shift on this assignment, which a new grid row copies. Null before the first shift.</summary>
    public ShiftDefaultsModel? LastShift { get; internal set; }

    /// <summary>Required credentials that did not cover a worked day. Empty when all are in order.</summary>
    [Required]
    public List<CredentialIssueModel> CredentialIssues { get; internal set; } = [];

    /// <summary>What the facility does about <see cref="CredentialIssues"/> at submit.</summary>
    [Required]
    [EnumDataType(typeof(CredentialGateConstants))]
    public CredentialGateConstants CredentialGate { get; internal set; }

    /// <summary>True when staff have cleared the gate for this timesheet.</summary>
    [Required]
    public bool CredentialGateOverridden { get; internal set; }
}

/// <summary>The shape of a shift without a date: what a new row starts from.</summary>
[ReadOnly(true)]
public class ShiftDefaultsModel : AbstractValidatableModel, IModel
{
    /// <summary>Local start, minutes after midnight.</summary>
    [Required]
    public int StartMinute { get; internal set; }

    [Required]
    public int DurationMinutes { get; internal set; }

    [Required]
    public int UnpaidBreakMinutes { get; internal set; }

    [Required]
    [EnumDataType(typeof(ShiftTypeConstants))]
    public ShiftTypeConstants ShiftType { get; internal set; }

    [MaxLength(DbEntity.ShiftEntry.MaxLengthValues.Unit)]
    public string? Unit { get; internal set; }
}

public class OpenTimesheetModel : IValidatableObject, IModel
{
    [Required]
    public Guid AssignmentId { get; set; }

    /// <summary>Any date in the week wanted.</summary>
    [Required]
    [LocalDateRange]
    public LocalDate Date { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>The filters the timesheet list and the board share.</summary>
public interface ITimesheetFilter
{
    Guid? AssignmentId { get; }
    Guid? FacilityId { get; }
    Guid? ClinicianId { get; }
    Guid? AccountManagerUserId { get; }
    TimesheetStatusConstants? Status { get; }
    WorkerTypeConstants? WorkerType { get; }
    LocalDate? From { get; }
    LocalDate? To { get; }
    string? Search { get; }
    bool? Flagged { get; }
}

/// <summary>One page of timesheets. 25 a page by default; sort with <c>Order</c> such as <c>weekStart,desc|clinicianName</c>.</summary>
public class TimesheetQueryModel : PagingCriteriaModel, ITimesheetFilter, IValidatableObject, IModel
{
    public Guid? AssignmentId { get; set; }
    public Guid? FacilityId { get; set; }
    public Guid? ClinicianId { get; set; }

    /// <summary>Only assignments owned by this account manager.</summary>
    public Guid? AccountManagerUserId { get; set; }


    [EnumDataType(typeof(TimesheetStatusConstants))]
    public TimesheetStatusConstants? Status { get; set; }

    /// <summary>Only W-2 or only 1099 clinicians.</summary>
    [EnumDataType(typeof(WorkerTypeConstants))]
    public WorkerTypeConstants? WorkerType { get; set; }

    /// <summary>Only weeks starting on or after this date.</summary>
    [LocalDateRange]
    public LocalDate? From { get; set; }

    /// <summary>Only weeks starting on or before this date.</summary>
    [LocalDateRange]
    public LocalDate? To { get; set; }

    /// <summary>True: only timesheets with an unacknowledged flag. False: only those without.</summary>
    public bool? Flagged { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
        => TimesheetFilters.Validate(this);
}

/// <summary>The board: every status with its totals and the first cards, under the same filters as the list.</summary>
public class TimesheetBoardQueryModel : TimesheetQueryModel
{
}

public static class TimesheetFilters
{
    public static IEnumerable<ValidationResult> Validate(ITimesheetFilter filter)
    {
        if (filter.From is not null && filter.To is not null && filter.To < filter.From)
            yield return new ValidationResult("The end date is before the start date.", [nameof(ITimesheetFilter.To)]);
    }
}

/// <summary>One status on the board: how many timesheets, their paid minutes and bill total, and the first cards.</summary>
[ReadOnly(true)]
public class TimesheetBoardColumnModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(TimesheetStatusConstants))]
    public TimesheetStatusConstants Status { get; internal set; }

    [Required]
    public int Count { get; internal set; }

    [Required]
    public int TotalPaidMinutes { get; internal set; }

    /// <summary>Null for a role without <c>BillRateView</c>.</summary>
    public decimal? BillTotal { get; internal set; }

    /// <summary>The first cards in the board's order; the rest load a page at a time from the list endpoint.</summary>
    [Required]
    public List<TimesheetListModel> Items { get; internal set; } = [];
}

[ReadOnly(true)]
public class TimesheetBoardModel : AbstractValidatableModel, IModel
{
    /// <summary>How many cards each column carries; the list endpoint serves the rest with this page size.</summary>
    [Required]
    public int PageSize { get; internal set; }

    [Required]
    public List<TimesheetBoardColumnModel> Columns { get; internal set; } = [];
}
