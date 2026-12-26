using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Utilities;

public static class Extensions
{
    /// <summary>The statuses in which the clinician can still change the entries.</summary>
    public static bool IsEditable(this TimesheetStatusConstants status)
        => status is TimesheetStatusConstants.Draft or TimesheetStatusConstants.Rejected;

    /// <summary>Needs Assignment (with Clinician and Facility), ShiftEntryList and ExpenseList loaded.</summary>
    public static T ToModel<T>(this DbEntity.Timesheet item, T target)
        where T : TimesheetListModel
    {
        var weekStart = LocalDate.FromDateOnly(item.WeekStart);

        target.TimesheetId = item.Id;
        target.AssignmentId = item.AssignmentId;
        target.ClinicianId = item.Assignment.ClinicianId;
        target.ClinicianName = item.Assignment.Clinician.FirstName + " " + item.Assignment.Clinician.LastName;
        target.FacilityId = item.Assignment.FacilityId;
        target.FacilityName = item.Assignment.Facility.Name;
        target.WeekStart = weekStart;
        target.WeekEnd = FacilityCalendar.WeekEndOf(weekStart);
        target.Status = item.Status;
        target.TotalPaidMinutes = item.PaidMinutes;
        target.ExpenseTotal = DerivedTotals.EffectiveExpenses(item.ExpenseList).Sum(x => x.PayAmount);
        target.PendingCorrectionCount = item.ShiftEntryList.Count(x => x.CorrectionStatus == CorrectionStatusConstants.Pending)
            + item.ExpenseList.Count(x => x.CorrectionStatus == CorrectionStatusConstants.Pending);
        target.SubmittedUtc = ToUtcLocal(item.SubmittedTimestamp);
        target.ApprovedUtc = ToUtcLocal(item.ApprovedTimestamp);
        target.WorkerType = item.Assignment.Clinician.WorkerType;
        target.AssignmentTitle = item.Assignment.Title;
        target.ApproverAttestationRequired = item.Assignment.Facility.ApproverAttestation;
        var open = item.FlagList.Where(x => x.AcknowledgedTimestamp == null).ToList();
        target.OpenFlagCount = open.Count;
        target.TopFlagSeverity = open.Count == 0 ? null : open.Max(x => x.Severity);
        return target;
    }

    /// <summary>The includes <see cref="ToBoardModel"/> needs, split so a page of timesheets is a few small queries.</summary>
    public static IQueryable<DbEntity.Timesheet> WithBoardIncludes(this IQueryable<DbEntity.Timesheet> source)
        => source
            .Include(x => x.Assignment).ThenInclude(x => x.Clinician)
            .Include(x => x.Assignment).ThenInclude(x => x.Facility)
            .Include(x => x.ShiftEntryList)
            .Include(x => x.ExpenseList)
            .Include(x => x.CalculatedLineList)
            .Include(x => x.ApprovalEventList)
            .Include(x => x.FlagList)
            .AsSplitQuery();

    public static TimesheetListModel ToListModel(this DbEntity.Timesheet item) => item.ToModel(new TimesheetListModel());

    /// <summary>
    /// The list model plus what the board needs from the calculation and the history. Needs CalculatedLineList and ApprovalEventList
    /// loaded too; the bill amount is left null unless <paramref name="canSeeBill"/>.
    /// </summary>
    public static TimesheetListModel ToBoardModel(this DbEntity.Timesheet item, bool canSeeBill)
    {
        var model = item.ToListModel();
        var hasCalculation = item.Status is TimesheetStatusConstants.Approved or TimesheetStatusConstants.Invoiced;
        model.OvertimeMinutes = item.CalculatedLineList
            .Where(x => x.RateType is RateTypeConstants.Overtime or RateTypeConstants.DoubleTime)
            .Sum(x => x.Minutes);
        model.BillAmount = canSeeBill && hasCalculation ? item.BillTotal ?? 0m : null;
        model.SubmissionCount = item.ApprovalEventList.Count(x => x.EventType == ApprovalEventTypeConstants.Submitted);
        return model;
    }

    public static TimesheetModel ToDetailModel(this DbEntity.Timesheet item)
    {
        var zone = DateTimeZoneProviders.Tzdb[item.Assignment.Facility.TimeZoneId];
        var model = item.ToModel(new TimesheetModel());
        model.TimeZoneId = item.Assignment.Facility.TimeZoneId;
        model.IsEditable = item.Status.IsEditable();
        model.Entries = item.ShiftEntryList
            .OrderBy(x => x.StartTimestamp).ThenBy(x => x.Id)
            .Select(x => x.ToModel(zone))
            .ToList();
        return model;
    }

    private static LocalDateTime? ToUtcLocal(DateTime? value)
        => value is null ? null : value.Value.ToLocalDateTime();
}
