using System.Text.RegularExpressions;
using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetBackup.Utilities;

public sealed record BackupShift(LocalDateTime Start, LocalDateTime End, int UnpaidBreakMinutes, int PaidMinutes, string Type, string? Unit, string? Note);

public sealed record BackupExpense(LocalDate Date, string Type, string Description, string? Detail, decimal Amount, int Receipts, bool Billable);

public sealed record BackupEvent(LocalDateTime OccurredUtc, string Actor, string What, string? Reason);

/// <summary>Everything the backup PDF prints for one timesheet. Rates are never part of it.</summary>
public sealed record TimesheetBackupData(
    string Clinician, string Facility, string? AssignmentTitle, LocalDate WeekStart, LocalDate WeekEnd, string Status, string TimeZoneId,
    int PaidMinutes, List<BackupShift> Shifts, List<BackupExpense> Expenses, List<AttestationModel> Signatures, List<BackupEvent> Events);

/// <summary>Collects the effective shifts, effective expenses, signatures and approval trail of timesheets for the backup PDF. No permission check: the caller has already decided which timesheets may be shown.</summary>
public static class TimesheetBackupBuilder
{
    /// <param name="billAmounts">True shows what the facility is billed for each expense; false shows what the clinician claimed.</param>
    public static async Task<List<TimesheetBackupData>> Build(DataContext context, IReadOnlyCollection<Guid> timesheetIds, bool billAmounts)
    {
        var sheets = await context.Timesheet
            .AsNoTracking()
            .Include(x => x.Assignment).ThenInclude(x => x.Clinician)
            .Include(x => x.Assignment).ThenInclude(x => x.Facility)
            .Include(x => x.ShiftEntryList)
            .Include(x => x.ExpenseList).ThenInclude(x => x.ExpenseReceiptList)
            .Include(x => x.ApprovalEventList)
            .Include(x => x.AttestationList)
            .AsSplitQuery()
            .Where(x => timesheetIds.Contains(x.Id))
            .ToListAsync();

        return sheets
            .OrderBy(x => x.Assignment.Clinician.LastName).ThenBy(x => x.Assignment.Clinician.FirstName).ThenBy(x => x.WeekStart)
            .Select(x => One(x, billAmounts))
            .ToList();
    }

    private static TimesheetBackupData One(DbEntity.Timesheet sheet, bool billAmounts)
    {
        var zone = DateTimeZoneProviders.Tzdb[sheet.Assignment.Facility.TimeZoneId];
        var weekStart = LocalDate.FromDateOnly(sheet.WeekStart);

        var shifts = DerivedTotals.Effective(sheet.ShiftEntryList)
            .OrderBy(x => x.StartTimestamp)
            .Select(x => x.ToModel(zone))
            .Select(x => new BackupShift(x.Start, x.End, x.UnpaidBreakMinutes, x.PaidMinutes, Words(x.ShiftType.ToString()), x.Unit, x.Note))
            .ToList();

        var expenses = DerivedTotals.EffectiveExpenses(sheet.ExpenseList)
            .OrderBy(x => x.ExpenseDate).ThenBy(x => x.Id)
            .Select(x => new BackupExpense(
                LocalDate.FromDateOnly(x.ExpenseDate),
                ExpenseRules.TypeLabel(x.ExpenseType),
                x.Description,
                x.ExpenseType == ExpenseTypeConstants.Mileage && x.Miles is { } miles
                    ? $"{miles:0.#} mi{(string.IsNullOrWhiteSpace(x.FromText) && string.IsNullOrWhiteSpace(x.ToText) ? string.Empty : $", {x.FromText} to {x.ToText}")}"
                    : null,
                billAmounts && x.IsBillable ? x.BillAmount : x.PayAmount,
                x.ExpenseReceiptList.Count,
                x.IsBillable))
            .ToList();

        var events = sheet.ApprovalEventList
            .OrderBy(x => x.OccurredTimestamp)
            .Select(x => new BackupEvent(x.OccurredTimestamp.ToLocalDateTime(), x.ActorName, Words(x.EventType.ToString()), x.Reason))
            .ToList();

        return new TimesheetBackupData(
            sheet.Assignment.Clinician.FirstName + " " + sheet.Assignment.Clinician.LastName,
            sheet.Assignment.Facility.Name, sheet.Assignment.Title, weekStart, FacilityCalendar.WeekEndOf(weekStart),
            Words(sheet.Status.ToString()), sheet.Assignment.Facility.TimeZoneId, DerivedTotals.PaidMinutes(sheet.ShiftEntryList),
            shifts, expenses, sheet.AttestationList.OrderBy(x => x.AttestedTimestamp).Select(x => x.ToModel()).ToList(), events);
    }

    /// <summary>"CorrectionRequested" as "Correction requested".</summary>
    private static string Words(string name)
    {
        var spaced = Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " ");
        return spaced.Length < 2 ? spaced : spaced[0] + spaced[1..].ToLowerInvariant();
    }
}
