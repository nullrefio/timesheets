using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Utilities;

public static class Extensions
{
    public static ShiftEntryModel ToModel(this DbEntity.ShiftEntry item, DateTimeZone zone) => new()
    {
        ShiftEntryId = item.Id,
        TimesheetId = item.TimesheetId,
        Start = FacilityCalendar.ToLocal(FacilityCalendar.FromUtc(item.StartTimestamp), zone),
        End = FacilityCalendar.ToLocal(FacilityCalendar.FromUtc(item.EndTimestamp), zone),
        UnpaidBreakMinutes = item.UnpaidBreakMinutes,
        PaidMinutes = FacilityCalendar.PaidMinutes(item.StartTimestamp, item.EndTimestamp, item.UnpaidBreakMinutes),
        ShiftType = item.ShiftType,
        Unit = item.Unit,
        Note = item.Note,
        AdjustsEntryId = item.AdjustsEntryId,
        IsVoid = item.IsVoid,
        CorrectionStatus = item.CorrectionStatus,
        AdjustmentReason = item.AdjustmentReason,
    };

    /// <summary>
    /// The entries that count toward pay and billing: not void, not a pending or rejected correction,
    /// and not replaced by an approved correction (<c>docs/pay-rules.md</c> section 6).
    /// </summary>
    public static IQueryable<DbEntity.ShiftEntry> Effective(this IQueryable<DbEntity.ShiftEntry> source, IQueryable<DbEntity.ShiftEntry> all)
        => source.Where(x => !x.IsVoid
            && (x.CorrectionStatus == CorrectionStatusConstants.NotApplicable || x.CorrectionStatus == CorrectionStatusConstants.Approved)
            && !all.Any(a => a.AdjustsEntryId == x.Id && a.CorrectionStatus == CorrectionStatusConstants.Approved));

    /// <summary>In-memory form of <see cref="Effective"/> for a timesheet's already-loaded entries.</summary>
    public static IEnumerable<DbEntity.ShiftEntry> Effective(this IEnumerable<DbEntity.ShiftEntry> entries)
    {
        return DerivedTotals.Effective(entries);
    }
}
