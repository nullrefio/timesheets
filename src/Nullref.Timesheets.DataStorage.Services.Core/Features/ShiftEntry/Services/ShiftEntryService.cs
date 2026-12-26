using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Services;

public interface IShiftEntryService
{
    [CommandMethod]
    Task<ShiftEntryModel> Add(Guid timesheetId, SaveShiftEntryModel model);
    [CommandMethod]
    Task<ShiftEntryModel> Update(Guid timesheetId, Guid shiftEntryId, SaveShiftEntryModel model);
    [CommandMethod]
    Task Delete(Guid timesheetId, Guid shiftEntryId);
    [CommandMethod]
    Task<BulkShiftEntryResultModel> Bulk(Guid timesheetId, SaveShiftEntriesModel model);
    [CommandMethod]
    Task<CopyPreviousResultModel> CopyPrevious(Guid timesheetId);
}

/// <summary>
/// A clinician records, changes and removes their own shifts while the timesheet is a draft or has been
/// rejected. Anything else is a correction (step 7), never an edit.
/// </summary>
/// <remarks>
/// <para>Rules, in the order they are checked:</para>
/// <list type="number">
/// <item>The timesheet is the caller's own and editable (404 otherwise, so ids do not leak).</item>
/// <item>Local times are resolved in the facility zone (<see cref="FacilityCalendar.ToInstant"/>, lenient at
/// daylight-saving edges), the shift is at most 24 hours long, and the break is shorter than the shift.</item>
/// <item>The shift's start falls in the timesheet's week and within the assignment dates: filing is by start
/// (<c>docs/pay-rules.md</c> section 1), so a shift that runs past midnight or past the week end stays on its
/// start week.</item>
/// <item>The shift overlaps none of the clinician's other effective shifts, on any assignment. One person
/// cannot work two shifts at once.</item>
/// </list>
/// </remarks>
[ScopedLifetime]
public class ShiftEntryService : ServiceBase, IShiftEntryService
{
    public ShiftEntryService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<ShiftEntryModel> Add(Guid timesheetId, SaveShiftEntryModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.TimesheetRecord);

        var timesheet = await OwnEditableTimesheet(timesheetId);
        var (zone, start, end) = ShiftEntryRules.Resolve(timesheet, model.Start, model.End, model.UnpaidBreakMinutes);
        await ShiftEntryRules.ThrowIfOverlap(_context, timesheet.Assignment.ClinicianId, null, null, start, end);

        var entity = new DbEntity.ShiftEntry { TimesheetId = timesheet.Id };
        Apply(entity, model, start, end);

        _context.ShiftEntry.Add(entity);
        await _context.SaveChangesAsync();

        return entity.ToModel(zone);
    }

    public async Task<ShiftEntryModel> Update(Guid timesheetId, Guid shiftEntryId, SaveShiftEntryModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.TimesheetRecord);

        var timesheet = await OwnEditableTimesheet(timesheetId);
        var entity = await FindEntry(timesheet, shiftEntryId);
        var (zone, start, end) = ShiftEntryRules.Resolve(timesheet, model.Start, model.End, model.UnpaidBreakMinutes);
        await ShiftEntryRules.ThrowIfOverlap(_context, timesheet.Assignment.ClinicianId, entity.Id, null, start, end);

        Apply(entity, model, start, end);
        await _context.SaveChangesAsync();

        return entity.ToModel(zone);
    }

    public async Task Delete(Guid timesheetId, Guid shiftEntryId)
    {
        await RequirePermission(PermissionConstants.TimesheetRecord);

        var timesheet = await OwnEditableTimesheet(timesheetId);
        var entity = await FindEntry(timesheet, shiftEntryId);

        _context.ShiftEntry.Remove(entity);
        await _context.SaveChangesAsync();
    }

    /// <summary>
    /// The week grid's save: adds, changes and deletes in one transaction under the same rules as the single-entry calls. Every row is checked
    /// before anything is written, rows are also checked against each other, and the first refusal names its row (<c>Add[2].Start</c>).
    /// </summary>
    public async Task<BulkShiftEntryResultModel> Bulk(Guid timesheetId, SaveShiftEntriesModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.TimesheetRecord);

        var timesheet = await OwnEditableTimesheet(timesheetId);
        var clinicianId = timesheet.Assignment.ClinicianId;

        var updateIds = model.Update.Select(x => x.ShiftEntryId).ToList();
        var ownEntries = await _context.ShiftEntry
            .Where(x => x.TimesheetId == timesheet.Id && x.AdjustsEntryId == null && (updateIds.Contains(x.Id) || model.DeleteIds.Contains(x.Id)))
            .ToListAsync();
        foreach (var id in updateIds.Concat(model.DeleteIds))
        {
            if (ownEntries.All(x => x.Id != id))
                throw new EntityNotFoundException(nameof(_context.ShiftEntry));
        }

        // Resolve every row first. The rows being changed or deleted stop counting against the database check;
        // the new picture is then checked row against row below.
        var planned = new List<(string Field, Guid? Id, Instant Start, Instant End)>();
        var resolvedAdd = new List<(SaveShiftEntryModel Row, Instant Start, Instant End)>();
        var resolvedUpdate = new List<(DbEntity.ShiftEntry Entity, SaveShiftEntryModel Row, Instant Start, Instant End)>();
        DateTimeZone zone = DateTimeZone.Utc;

        for (var i = 0; i < model.Add.Count; i++)
        {
            var row = model.Add[i];
            var (z, start, end) = ResolveRow(timesheet, row, $"{nameof(model.Add)}[{i}]");
            zone = z;
            resolvedAdd.Add((row, start, end));
            planned.Add(($"{nameof(model.Add)}[{i}]", null, start, end));
        }

        for (var i = 0; i < model.Update.Count; i++)
        {
            var item = model.Update[i];
            var entity = ownEntries.Single(x => x.Id == item.ShiftEntryId);
            var (z, start, end) = ResolveRow(timesheet, item.Entry, $"{nameof(model.Update)}[{i}]");
            zone = z;
            resolvedUpdate.Add((entity, item.Entry, start, end));
            planned.Add(($"{nameof(model.Update)}[{i}]", entity.Id, start, end));
        }

        for (var i = 0; i < planned.Count; i++)
        {
            for (var j = i + 1; j < planned.Count; j++)
            {
                if (planned[i].Start < planned[j].End && planned[i].End > planned[j].Start)
                    throw new RequestValidationException($"{planned[j].Field}.Start", "The shift overlaps another shift in this save.");
            }
        }

        var leaving = updateIds.Concat(model.DeleteIds).ToList();
        foreach (var row in planned)
        {
            var startUtc = row.Start.ToDateTimeUtc();
            var endUtc = row.End.ToDateTimeUtc();
            var clash = await _context.ShiftEntry
                .AsNoTracking()
                .Where(x => x.Timesheet.Assignment.ClinicianId == clinicianId && !leaving.Contains(x.Id))
                .Effective(_context.ShiftEntry)
                .AnyAsync(x => x.StartTimestamp < endUtc && x.EndTimestamp > startUtc);
            if (clash)
                throw new RequestValidationException($"{row.Field}.Start", "The shift overlaps another recorded shift.");
        }

        var added = new List<DbEntity.ShiftEntry>();
        foreach (var (row, start, end) in resolvedAdd)
        {
            var entity = new DbEntity.ShiftEntry { TimesheetId = timesheet.Id };
            Apply(entity, row, start, end);
            _context.ShiftEntry.Add(entity);
            added.Add(entity);
        }

        foreach (var (entity, row, start, end) in resolvedUpdate)
            Apply(entity, row, start, end);

        _context.ShiftEntry.RemoveRange(ownEntries.Where(x => model.DeleteIds.Contains(x.Id)));
        await _context.SaveChangesAsync();

        return new BulkShiftEntryResultModel
        {
            Added = added.Select(x => x.ToModel(zone)).ToList(),
            Updated = resolvedUpdate.Select(x => x.Entity.ToModel(zone)).ToList(),
            DeletedIds = model.DeleteIds.ToList(),
        };
    }

    /// <summary>
    /// Copies last week's live shifts (corrections resolved, voids left out) onto this week, seven days later by the wall clock, with the notes
    /// cleared. A row that would clash, or land outside the assignment, is left out and listed; the rest are kept.
    /// </summary>
    public async Task<CopyPreviousResultModel> CopyPrevious(Guid timesheetId)
    {
        await RequirePermission(PermissionConstants.TimesheetRecord);

        var timesheet = await OwnEditableTimesheet(timesheetId);
        var previousWeek = timesheet.WeekStart.AddDays(-7);
        var previous = await _context.Timesheet
            .Include(x => x.ShiftEntryList)
            .FirstOrDefaultAsync(x => x.AssignmentId == timesheet.AssignmentId && x.WeekStart == previousWeek);

        var source = previous is null
            ? []
            : previous.ShiftEntryList.Effective().OrderBy(x => x.StartTimestamp).ThenBy(x => x.Id).ToList();

        var zone = DateTimeZoneProviders.Tzdb[timesheet.Assignment.Facility.TimeZoneId];
        var result = new CopyPreviousResultModel { NothingToCopy = source.Count == 0 };
        var clinicianId = timesheet.Assignment.ClinicianId;
        var taken = new List<(Instant Start, Instant End)>();
        var copied = new List<DbEntity.ShiftEntry>();

        foreach (var original in source)
        {
            var localStart = FacilityCalendar.ToLocal(FacilityCalendar.FromUtc(original.StartTimestamp), zone).PlusDays(7);
            var localEnd = FacilityCalendar.ToLocal(FacilityCalendar.FromUtc(original.EndTimestamp), zone).PlusDays(7);

            try
            {
                var (_, start, end) = ShiftEntryRules.Resolve(timesheet, localStart, localEnd, original.UnpaidBreakMinutes);
                if (taken.Any(x => x.Start < end && x.End > start))
                    throw new RequestValidationException("Start", "The shift overlaps another recorded shift.");
                await ShiftEntryRules.ThrowIfOverlap(_context, clinicianId, null, null, start, end);

                var entity = new DbEntity.ShiftEntry { TimesheetId = timesheet.Id };
                Apply(entity, new SaveShiftEntryModel
                {
                    Start = localStart,
                    End = localEnd,
                    UnpaidBreakMinutes = original.UnpaidBreakMinutes,
                    ShiftType = original.ShiftType,
                    Unit = original.Unit,
                    Note = null,
                }, start, end);
                _context.ShiftEntry.Add(entity);
                copied.Add(entity);
                taken.Add((start, end));
            }
            catch (RequestValidationException ex)
            {
                result.Skipped.Add(new CopySkippedModel { Start = localStart, Reason = ReasonOf(ex) });
            }
        }

        if (copied.Count > 0)
            await _context.SaveChangesAsync();

        result.Copied = copied.Select(x => x.ToModel(zone)).ToList();
        return result;
    }

    /// <summary>The first message the validation exception carries (the exception's own text is a generic summary).</summary>
    private static string ReasonOf(RequestValidationException ex)
        => ex.Errors?.Values.SelectMany(x => x).Select(x => x.Message).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? ex.Message;

    private static (DateTimeZone Zone, Instant Start, Instant End) ResolveRow(DbEntity.Timesheet timesheet, SaveShiftEntryModel row, string field)
    {
        try
        {
            row.Validate();
            return ShiftEntryRules.Resolve(timesheet, row.Start, row.End, row.UnpaidBreakMinutes);
        }
        catch (RequestValidationException ex)
        {
            var property = ex.Errors?.Select(x => x.Key).FirstOrDefault() ?? "Start";
            throw new RequestValidationException($"{field}.{property}", ex.Message);
        }
    }

    private async Task<DbEntity.Timesheet> OwnEditableTimesheet(Guid timesheetId)
    {
        var clinicianId = await GetCallerClinicianId();

        var timesheet = await _context.Timesheet
            .Include(x => x.Assignment).ThenInclude(x => x.Facility)
            .FirstOrDefaultAsync(x => x.Id == timesheetId && x.Assignment.ClinicianId == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.Timesheet));

        if (!timesheet.Status.IsEditable())
            throw new RequestValidationException(nameof(timesheetId), "The timesheet can no longer be edited. Ask for a correction.");

        return timesheet;
    }

    private async Task<DbEntity.ShiftEntry> FindEntry(DbEntity.Timesheet timesheet, Guid shiftEntryId)
    {
        // Corrections are never edited here: only the clinician's own original entries.
        return await _context.ShiftEntry
            .FirstOrDefaultAsync(x => x.Id == shiftEntryId && x.TimesheetId == timesheet.Id && x.AdjustsEntryId == null)
            .ThrowIfNotFoundAsync(nameof(_context.ShiftEntry));
    }

    private static void Apply(DbEntity.ShiftEntry entity, SaveShiftEntryModel model, Instant start, Instant end)
    {
        entity.StartTimestamp = start.ToDateTimeUtc();
        entity.EndTimestamp = end.ToDateTimeUtc();
        entity.UnpaidBreakMinutes = model.UnpaidBreakMinutes;
        entity.ShiftType = model.ShiftType;
        entity.Unit = model.Unit;
        entity.Note = model.Note;
    }
}
