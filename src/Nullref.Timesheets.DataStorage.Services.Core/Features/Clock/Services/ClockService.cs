using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Clock.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Clock.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Clock.Services;

public interface IClockService
{
    [QueryMethod]
    Task<ClockStatusModel> Status();
    [CommandMethod]
    Task<ClockStatusModel> Punch(SaveClockPunchModel model);
    [CommandMethod]
    Task<ClockStatusModel> Discard();
    [QueryMethod]
    Task<List<ClockPunchModel>> ListPunches(Guid timesheetId);
}

/// <summary>
/// The clinician's time clock: clock in, optional breaks, clock out.
/// </summary>
/// <remarks>
/// <para>
/// A session runs from a clock-in to the clock-out that closes it, and a clinician has at most one open session across all assignments.
/// Clocking out turns the session into a shift: start is the clock-in and end the clock-out, both to the minute, with the summed breaks as the unpaid break.
/// If the week already has a not-yet-corrected shift row that starts within an hour of the clock-in (the row a shift template filled in) and no punch has
/// claimed it, that row is updated rather than a second one added. The shift follows every rule of a hand-typed one (<see cref="ShiftEntryRules"/>),
/// and the week must still be editable, so a punch cannot change a submitted week.
/// </para>
/// <para>
/// Position is optional. A punch outside the facility's geofence is kept and flagged (the approver sees it); one without a position is recorded as
/// "location not shared". The position is stored with the punch and is never used for anything else.
/// </para>
/// </remarks>
[ScopedLifetime]
public class ClockService : ServiceBase, IClockService
{
    /// <summary>How close (minutes) an existing unclaimed shift row's start must be to the clock-in for the session to fill it in.</summary>
    public const int MatchWindowMinutes = 60;

    private readonly IFacilityGeocoder _geocoder;

    public ClockService(IServiceConfiguration serviceConfiguration, IFacilityGeocoder geocoder)
        : base(serviceConfiguration)
    {
        _geocoder = geocoder.ThrowIfArgumentNull();
    }

    public async Task<ClockStatusModel> Status()
    {
        await RequirePermission(PermissionConstants.TimesheetRecord);
        var clinicianId = await ClinicianId();
        return await Describe(clinicianId, await LoadSession(clinicianId), null, null);
    }

    public async Task<ClockStatusModel> Punch(SaveClockPunchModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.TimesheetRecord);

        var clinicianId = await ClinicianId();
        var session = await LoadSession(clinicianId);
        var now = _dateService.CurrentDate;
        now = new DateTime(now.Ticks - (now.Ticks % TimeSpan.TicksPerSecond), DateTimeKind.Utc);

        return model.Kind switch
        {
            ClockPunchKindConstants.ClockIn => await ClockIn(clinicianId, session, model, now),
            ClockPunchKindConstants.BreakStart => await BreakStart(clinicianId, session, model, now),
            ClockPunchKindConstants.BreakEnd => await BreakEnd(clinicianId, session, model, now),
            ClockPunchKindConstants.ClockOut => await ClockOut(clinicianId, session, model, now),
            _ => throw new RequestValidationException(nameof(model.Kind), "Choose what to record."),
        };
    }

    /// <summary>Forgets the open session: its punches are removed and no shift is made. For a clock-in that was forgotten for more than a day.</summary>
    public async Task<ClockStatusModel> Discard()
    {
        await RequirePermission(PermissionConstants.TimesheetRecord);
        var clinicianId = await ClinicianId();
        var session = await LoadSession(clinicianId);
        if (session is null)
            throw new RequestValidationException("Kind", "You are not clocked in.");

        _context.ClockPunch.RemoveRange(session.Punches);
        await _context.SaveChangesAsync();
        return await Describe(clinicianId, null, null, null);
    }

    public async Task<List<ClockPunchModel>> ListPunches(Guid timesheetId)
    {
        var timesheet = await (await VisibleTimesheets())
            .Include(x => x.Assignment).ThenInclude(x => x.Facility)
            .FirstOrDefaultAsync(x => x.Id == timesheetId)
            .ThrowIfNotFoundAsync(nameof(_context.Timesheet));

        var zone = DateTimeZoneProviders.Tzdb[timesheet.Assignment.Facility.TimeZoneId];
        var weekStart = LocalDate.FromDateOnly(timesheet.WeekStart);
        var from = weekStart.AtMidnight().InZoneLeniently(zone).ToInstant().ToDateTimeUtc();
        var to = FacilityCalendar.WeekEndOf(weekStart).PlusDays(1).AtMidnight().InZoneLeniently(zone).ToInstant().ToDateTimeUtc();

        var rows = await _context.ClockPunch
            .AsNoTracking()
            .Where(x => x.AssignmentId == timesheet.AssignmentId && x.PunchTimestamp >= from && x.PunchTimestamp < to)
            .OrderBy(x => x.PunchTimestamp)
            .ThenBy(x => x.Kind)
            .ToListAsync();

        return rows.Select(x => ClockRules.ToModel(x, zone)).ToList();
    }

    private async Task<ClockStatusModel> ClockIn(Guid clinicianId, Session? session, SaveClockPunchModel model, DateTime now)
    {
        if (session is not null)
            throw new RequestValidationException(nameof(model.Kind), "You are already clocked in. Clock out first.");

        var choices = await Choices(clinicianId);
        var assignmentId = model.AssignmentId ?? (choices.Count == 1 ? choices[0].AssignmentId : (Guid?)null);
        if (assignmentId is null)
            throw new RequestValidationException(nameof(model.AssignmentId), choices.Count == 0 ? "You have no assignment to clock in to today." : "Choose which assignment to clock in to.");
        if (choices.All(x => x.AssignmentId != assignmentId))
            throw new RequestValidationException(nameof(model.AssignmentId), "That assignment cannot be clocked in to today.");

        var assignment = await _context.Assignment.Include(x => x.Facility).FirstAsync(x => x.Id == assignmentId);

        // A week that was already submitted cannot take a new shift; say so now, not after a day's work.
        var zone = DateTimeZoneProviders.Tzdb[assignment.Facility.TimeZoneId];
        var today = FacilityCalendar.ToLocal(FacilityCalendar.FromUtc(now), zone).Date;
        var weekStart = FacilityCalendar.WeekStartOf(today, assignment.Facility.WeekStartDay).ToDateOnly();
        var locked = await _context.Timesheet.AnyAsync(x => x.AssignmentId == assignment.Id && x.WeekStart == weekStart && !(x.Status == TimesheetStatusConstants.Draft || x.Status == TimesheetStatusConstants.Rejected));
        if (locked)
            throw new RequestValidationException(nameof(model.AssignmentId), "This week's timesheet has already been submitted, so it cannot take a new shift. Ask for a correction.");

        var punch = await NewPunch(assignment, ClockPunchKindConstants.ClockIn, model, now);
        await _context.SaveChangesAsync();
        return await Describe(clinicianId, await LoadSession(clinicianId), punch, null);
    }

    private async Task<ClockStatusModel> BreakStart(Guid clinicianId, Session? session, SaveClockPunchModel model, DateTime now)
    {
        var open = session ?? throw new RequestValidationException(nameof(model.Kind), "Clock in before starting a break.");
        if (open.BreakStarted is not null)
            throw new RequestValidationException(nameof(model.Kind), "You are already on a break.");

        var assignment = await _context.Assignment.Include(x => x.Facility).FirstAsync(x => x.Id == open.AssignmentId);
        var punch = await NewPunch(assignment, ClockPunchKindConstants.BreakStart, model, now);
        await _context.SaveChangesAsync();
        return await Describe(clinicianId, await LoadSession(clinicianId), punch, null);
    }

    private async Task<ClockStatusModel> BreakEnd(Guid clinicianId, Session? session, SaveClockPunchModel model, DateTime now)
    {
        var open = session ?? throw new RequestValidationException(nameof(model.Kind), "You are not clocked in.");
        if (open.BreakStarted is null)
            throw new RequestValidationException(nameof(model.Kind), "You are not on a break.");

        var assignment = await _context.Assignment.Include(x => x.Facility).FirstAsync(x => x.Id == open.AssignmentId);
        var punch = await NewPunch(assignment, ClockPunchKindConstants.BreakEnd, model, now);
        await _context.SaveChangesAsync();
        return await Describe(clinicianId, await LoadSession(clinicianId), punch, null);
    }

    private async Task<ClockStatusModel> ClockOut(Guid clinicianId, Session? session, SaveClockPunchModel model, DateTime now)
    {
        var open = session ?? throw new RequestValidationException(nameof(model.Kind), "You are not clocked in.");

        if (now - open.Started > TimeSpan.FromHours(ShiftEntryRules.MaxShiftHours))
            throw new RequestValidationException(nameof(model.Kind), $"You have been clocked in for more than {ShiftEntryRules.MaxShiftHours} hours. Discard this session and enter the shift in your week.");

        var assignment = await _context.Assignment.Include(x => x.Facility).FirstAsync(x => x.Id == open.AssignmentId);
        var zone = DateTimeZoneProviders.Tzdb[assignment.Facility.TimeZoneId];

        // A break still running is closed at the moment of clock-out.
        var breakMinutes = open.BreakMinutes;
        if (open.BreakStarted is { } breakStarted)
        {
            breakMinutes += WholeMinutes(now - breakStarted);
        }

        var start = Truncate(open.Started);
        var end = Truncate(now);
        if (end <= start)
            throw new RequestValidationException(nameof(model.Kind), "That session is under a minute long. Discard it, or wait a minute before clocking out.");

        var startInstant = FacilityCalendar.FromUtc(start);
        var endInstant = FacilityCalendar.FromUtc(end);
        var localStart = FacilityCalendar.ToLocal(startInstant, zone);
        var localEnd = FacilityCalendar.ToLocal(endInstant, zone);

        var timesheet = await TimesheetFor(assignment, localStart.Date);
        if (!timesheet.Status.IsEditable())
            throw new RequestValidationException(nameof(model.Kind), "This week's timesheet has already been submitted, so it cannot take the shift. Ask for a correction.");

        var (_, resolvedStart, resolvedEnd) = ShiftEntryRules.Resolve(timesheet, localStart, localEnd, breakMinutes);

        var claimed = _context.ClockPunch.Where(x => x.ShiftEntryId != null).Select(x => x.ShiftEntryId);
        var windowFrom = start.AddMinutes(-MatchWindowMinutes);
        var windowTo = start.AddMinutes(MatchWindowMinutes);
        var match = await _context.ShiftEntry
            .Where(x => x.TimesheetId == timesheet.Id && x.AdjustsEntryId == null && !x.IsVoid
                && x.StartTimestamp >= windowFrom && x.StartTimestamp <= windowTo && !claimed.Contains(x.Id))
            .OrderBy(x => x.StartTimestamp)
            .FirstOrDefaultAsync();

        await ShiftEntryRules.ThrowIfOverlap(_context, clinicianId, match?.Id, null, resolvedStart, resolvedEnd);

        // Everything is checked; from here on the session is written.
        if (open.BreakStarted is not null)
            _context.ClockPunch.Add(Build(assignment.Id, ClockPunchKindConstants.BreakEnd, now, null, ClockLocationConstants.NotShared, null, null));
        if (_context.Entry(timesheet).State == EntityState.Detached)
            _context.Timesheet.Add(timesheet);

        var entry = match ?? new DbEntity.ShiftEntry { TimesheetId = timesheet.Id, ShiftType = ShiftTypeConstants.Regular };
        entry.StartTimestamp = resolvedStart.ToDateTimeUtc();
        entry.EndTimestamp = resolvedEnd.ToDateTimeUtc();
        entry.UnpaidBreakMinutes = breakMinutes;
        if (match is null)
            _context.ShiftEntry.Add(entry);

        var punch = await NewPunch(assignment, ClockPunchKindConstants.ClockOut, model, now);
        punch.ShiftEntryId = entry.Id;
        await _context.SaveChangesAsync();

        return await Describe(clinicianId, null, punch, entry.ToModel(zone));
    }

    // ---- session ----

    /// <summary>The open session: the punches since the last clock-in that has no clock-out after it.</summary>
    private sealed class Session
    {
        public Guid AssignmentId { get; init; }
        public DateTime Started { get; init; }
        public DateTime? BreakStarted { get; init; }
        public int BreakMinutes { get; init; }
        public ClockLocationConstants Location { get; init; }
        public List<DbEntity.ClockPunch> Punches { get; init; } = [];
    }

    private async Task<Session?> LoadSession(Guid clinicianId)
    {
        var lastBoundary = await _context.ClockPunch
            .AsNoTracking()
            .Where(x => x.Assignment.ClinicianId == clinicianId && (x.Kind == ClockPunchKindConstants.ClockIn || x.Kind == ClockPunchKindConstants.ClockOut))
            .OrderByDescending(x => x.PunchTimestamp)
            .ThenBy(x => x.Kind)
            .FirstOrDefaultAsync();

        if (lastBoundary is not { Kind: ClockPunchKindConstants.ClockIn })
            return null;

        var punches = await _context.ClockPunch
            .Where(x => x.AssignmentId == lastBoundary.AssignmentId && x.PunchTimestamp >= lastBoundary.PunchTimestamp)
            .OrderBy(x => x.PunchTimestamp)
            .ThenBy(x => x.Kind)
            .ToListAsync();

        DateTime? breakStarted = null;
        var minutes = 0;
        foreach (var punch in punches)
        {
            if (punch.Kind == ClockPunchKindConstants.BreakStart)
                breakStarted = punch.PunchTimestamp;
            else if (punch.Kind == ClockPunchKindConstants.BreakEnd && breakStarted is { } began)
            {
                minutes += WholeMinutes(punch.PunchTimestamp - began);
                breakStarted = null;
            }
        }

        return new Session
        {
            AssignmentId = lastBoundary.AssignmentId,
            Started = lastBoundary.PunchTimestamp,
            BreakStarted = breakStarted,
            BreakMinutes = minutes,
            Location = lastBoundary.LocationStatus,
            Punches = punches,
        };
    }

    private async Task<ClockStatusModel> Describe(Guid clinicianId, Session? session, DbEntity.ClockPunch? last, ShiftEntryModel? entry)
    {
        var model = new ClockStatusModel
        {
            IsClockedIn = session is not null,
            Choices = await Choices(clinicianId),
            ShiftEntry = entry,
        };

        if (last is not null)
        {
            var zone = await ZoneOf(last.AssignmentId);
            model.LastPunch = ClockRules.ToModel(last, zone);
        }

        if (session is not null)
        {
            var assignment = await _context.Assignment.AsNoTracking().Include(x => x.Facility).FirstAsync(x => x.Id == session.AssignmentId);
            model.AssignmentId = session.AssignmentId;
            model.FacilityName = assignment.Facility.Name;
            model.ClockedInUtc = session.Started.ToLocalDateTime();
            model.ClockedInLocal = FacilityCalendar.ToLocal(FacilityCalendar.FromUtc(session.Started), DateTimeZoneProviders.Tzdb[assignment.Facility.TimeZoneId]);
            model.OnBreak = session.BreakStarted is not null;
            model.BreakStartedUtc = session.BreakStarted is { } b ? b.ToLocalDateTime() : null;
            model.BreakMinutes = session.BreakMinutes;
            model.LocationStatus = session.Location;
        }

        return model;
    }

    /// <summary>The caller's active assignments whose dates cover today in the facility's zone.</summary>
    private async Task<List<ClockChoiceModel>> Choices(Guid clinicianId)
    {
        var rows = await _context.Assignment
            .AsNoTracking()
            .Include(x => x.Facility)
            .Where(x => x.ClinicianId == clinicianId && x.Status == AssignmentStatusConstants.Active && x.Facility.IsActive)
            .ToListAsync();

        var choices = new List<ClockChoiceModel>();
        foreach (var row in rows.OrderBy(x => x.Facility.Name).ThenBy(x => x.Title))
        {
            var zone = DateTimeZoneProviders.Tzdb[row.Facility.TimeZoneId];
            var today = FacilityCalendar.ToLocal(FacilityCalendar.FromUtc(_dateService.CurrentDate), zone).Date.ToDateOnly();
            if (today < row.StartDate || today > row.EndDate)
                continue;

            choices.Add(new ClockChoiceModel { AssignmentId = row.Id, FacilityName = row.Facility.Name, Title = row.Title });
        }

        return choices;
    }

    private async Task<Guid> ClinicianId()
        => await GetCallerClinicianId() ?? throw new RequestValidationException("Kind", "Your account is not linked to a clinician.");

    private async Task<DateTimeZone> ZoneOf(Guid assignmentId)
    {
        var zoneId = await _context.Assignment.AsNoTracking().Where(x => x.Id == assignmentId).Select(x => x.Facility.TimeZoneId).FirstAsync();
        return DateTimeZoneProviders.Tzdb[zoneId];
    }

    /// <summary>The week's timesheet for the assignment, created when there is none yet.</summary>
    private async Task<DbEntity.Timesheet> TimesheetFor(DbEntity.Assignment assignment, LocalDate day)
    {
        var weekStart = FacilityCalendar.WeekStartOf(day, assignment.Facility.WeekStartDay).ToDateOnly();
        var timesheet = await _context.Timesheet
            .Include(x => x.Assignment).ThenInclude(x => x.Facility)
            .FirstOrDefaultAsync(x => x.AssignmentId == assignment.Id && x.WeekStart == weekStart);

        if (timesheet is null)
        {
            // Not added to the context yet: a refused clock-out must leave nothing behind.
            timesheet = new DbEntity.Timesheet { AssignmentId = assignment.Id, WeekStart = weekStart, Assignment = assignment };
        }

        return timesheet;
    }

    // ---- punches ----

    private async Task<DbEntity.ClockPunch> NewPunch(DbEntity.Assignment assignment, ClockPunchKindConstants kind, SaveClockPunchModel model, DateTime now)
    {
        var facility = assignment.Facility;
        if (facility.Latitude is null && model.Latitude is not null)
            await _geocoder.Fill(facility);

        var (status, distance) = ClockRules.Locate(model.Latitude, model.Longitude, facility.Latitude, facility.Longitude, facility.GeofenceMeters);
        var punch = Build(assignment.Id, kind, now, model, status, distance, model.AccuracyMeters);
        _context.ClockPunch.Add(punch);
        return punch;
    }

    private static DbEntity.ClockPunch Build(
        Guid assignmentId, ClockPunchKindConstants kind, DateTime now, SaveClockPunchModel? model, ClockLocationConstants status, int? distance, int? accuracy)
        => new()
        {
            AssignmentId = assignmentId,
            Kind = kind,
            PunchTimestamp = now,
            Latitude = model?.Latitude,
            Longitude = model?.Longitude,
            AccuracyMeters = accuracy,
            LocationStatus = status,
            DistanceMeters = distance,
        };

    private static int WholeMinutes(TimeSpan span) => (int)Math.Round(span.TotalMinutes, MidpointRounding.AwayFromZero);

    private static DateTime Truncate(DateTime value) => new(value.Ticks - (value.Ticks % TimeSpan.TicksPerMinute), DateTimeKind.Utc);
}
