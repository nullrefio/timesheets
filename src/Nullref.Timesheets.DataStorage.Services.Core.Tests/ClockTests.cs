using Nullref.Common.ModelBases;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Clock.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Clock.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Clock.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Services;
using Nullref.Timesheets.DataStorage.Services.Core.RecurringJobs;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>Step 34: the time clock, its geofence, the facility geocoder and the reminders.</summary>
public class ClockTests
{
    // Chicago, and a point about 1.1 km north of it.
    private const decimal Lat = 41.878100m;
    private const decimal Lon = -87.629800m;
    private const decimal FarLat = 41.888100m;

    private sealed class MovableClock(DateTime now) : IDateService
    {
        public DateTime Value { get; set; } = now;
        public DateTime CurrentDate => Value;
        public Func<DateTime> Function => () => Value;
        public DateTime Today => Value.Date;
    }

    private static async Task<(Scenario S, MovableClock Clock, IClockService Clocks)> Start(IZipCoordinateLookup? lookup = null)
    {
        var clock = new MovableClock(ServiceHarness.Now);
        var s = await Scenario.Create(configure: services =>
        {
            services.AddSingleton<IDateService>(clock);
            if (lookup is not null)
                services.AddSingleton(lookup);
        });
        s.Harness.SignInAs(s.ClinicianUser);
        return (s, clock, s.Harness.Get<IClockService>());
    }

    private static SaveClockPunchModel In(decimal? lat = null, decimal? lon = null) => new() { Kind = ClockPunchKindConstants.ClockIn, Latitude = lat, Longitude = lon };
    private static SaveClockPunchModel Out() => new() { Kind = ClockPunchKindConstants.ClockOut };
    private static SaveClockPunchModel Kind(ClockPunchKindConstants kind) => new() { Kind = kind };

    private sealed class FixedLookup(GeocodedPoint? point) : IZipCoordinateLookup
    {
        public int Calls { get; private set; }

        public Task<GeocodedPoint?> Find(string zipCode)
        {
            Calls++;
            return Task.FromResult(point);
        }
    }

    [Fact]
    public async Task ClockInBreakClockOut_CreatesTheShiftWithTheBreak()
    {
        // Arrange: 07:00 local (12:00 UTC) on Wednesday 2026-10-14.
        var (s, clock, clocks) = await Start();
        using var _ = s;

        // Act
        var started = await clocks.Punch(In());
        clock.Value = clock.Value.AddHours(4);
        await clocks.Punch(Kind(ClockPunchKindConstants.BreakStart));
        clock.Value = clock.Value.AddMinutes(30);
        await clocks.Punch(Kind(ClockPunchKindConstants.BreakEnd));
        clock.Value = clock.Value.AddHours(4);
        var finished = await clocks.Punch(Out());

        // Assert
        Assert.True(started.IsClockedIn);
        Assert.False(finished.IsClockedIn);
        var entry = Assert.IsType<ShiftEntryModel>(finished.ShiftEntry);
        Assert.Equal(new LocalDateTime(2026, 10, 14, 7, 0), entry.Start);
        Assert.Equal(new LocalDateTime(2026, 10, 14, 15, 30), entry.End);
        Assert.Equal(30, entry.UnpaidBreakMinutes);
        Assert.Equal(480, entry.PaidMinutes);
        Assert.Equal(4, await s.Context.ClockPunch.CountAsync());
        Assert.Equal(entry.ShiftEntryId, (await s.Context.ClockPunch.SingleAsync(x => x.Kind == ClockPunchKindConstants.ClockOut)).ShiftEntryId);
    }

    [Fact]
    public async Task StatusWhileClockedIn_CarriesTheStartAndTheBreakState()
    {
        var (s, clock, clocks) = await Start();
        using var _ = s;
        await clocks.Punch(In());
        clock.Value = clock.Value.AddHours(1);
        await clocks.Punch(Kind(ClockPunchKindConstants.BreakStart));

        var status = await clocks.Status();

        Assert.True(status.IsClockedIn);
        Assert.True(status.OnBreak);
        Assert.Equal(new LocalDateTime(2026, 10, 14, 12, 0), status.ClockedInUtc);
        Assert.Equal(new LocalDateTime(2026, 10, 14, 7, 0), status.ClockedInLocal);
        Assert.Equal(new LocalDateTime(2026, 10, 14, 13, 0), status.BreakStartedUtc);
        Assert.Equal("Lakeside", status.FacilityName);
    }

    [Fact]
    public async Task ClockingOutDuringABreak_ClosesTheBreakAtThatMoment()
    {
        var (s, clock, clocks) = await Start();
        using var _ = s;
        await clocks.Punch(In());
        clock.Value = clock.Value.AddHours(5);
        await clocks.Punch(Kind(ClockPunchKindConstants.BreakStart));
        clock.Value = clock.Value.AddMinutes(45);

        var finished = await clocks.Punch(Out());

        Assert.Equal(45, finished.ShiftEntry!.UnpaidBreakMinutes);
        Assert.Equal(1, await s.Context.ClockPunch.CountAsync(x => x.Kind == ClockPunchKindConstants.BreakEnd));
    }

    [Fact]
    public async Task ClockingInTwice_IsRefused()
    {
        var (s, _, clocks) = await Start();
        using var _s = s;
        await clocks.Punch(In());

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => clocks.Punch(In()));

        Assert.Contains("already clocked in", ex.Errors!.Values.SelectMany(x => x).First().Message);
        Assert.Equal(1, await s.Context.ClockPunch.CountAsync());
    }

    [Theory]
    [InlineData(ClockPunchKindConstants.ClockOut)]
    [InlineData(ClockPunchKindConstants.BreakStart)]
    [InlineData(ClockPunchKindConstants.BreakEnd)]
    public async Task APunchThatNeedsASession_WhenNotClockedIn_IsRefused(ClockPunchKindConstants kind)
    {
        var (s, _, clocks) = await Start();
        using var _s = s;

        await Assert.ThrowsAsync<RequestValidationException>(() => clocks.Punch(Kind(kind)));

        Assert.Empty(await s.Context.ClockPunch.ToListAsync());
    }

    [Fact]
    public async Task EndingABreakThatNeverStarted_IsRefused()
    {
        var (s, _, clocks) = await Start();
        using var _s = s;
        await clocks.Punch(In());

        await Assert.ThrowsAsync<RequestValidationException>(() => clocks.Punch(Kind(ClockPunchKindConstants.BreakEnd)));
    }

    [Fact]
    public async Task ClockingIn_WithTwoAssignmentsToday_NeedsOneChosen()
    {
        var (s, _, clocks) = await Start();
        using var _s = s;
        var second = new Assignment
        {
            ClinicianId = s.Clinician.Id, FacilityId = s.OtherFacility.Id, StartDate = new DateOnly(2026, 9, 1), EndDate = new DateOnly(2026, 12, 31),
            Status = AssignmentStatusConstants.Active, Title = "Second",
        };
        s.Context.Assignment.Add(second);
        await s.Context.SaveChangesAsync();

        var status = await clocks.Status();
        await Assert.ThrowsAsync<RequestValidationException>(() => clocks.Punch(In()));
        var chosen = await clocks.Punch(new SaveClockPunchModel { Kind = ClockPunchKindConstants.ClockIn, AssignmentId = second.Id });

        Assert.Equal(2, status.Choices.Count);
        Assert.Equal("Elsewhere", chosen.FacilityName);
    }

    [Fact]
    public async Task AnAssignmentThatIsNotMine_CannotBeClockedInTo()
    {
        var (s, _, clocks) = await Start();
        using var _s = s;
        var other = new Clinician { FirstName = "Other", LastName = "Person", Email = "other@example.com" };
        s.Context.Clinician.Add(other);
        var theirs = new Assignment { ClinicianId = other.Id, FacilityId = s.Facility.Id, StartDate = new DateOnly(2026, 9, 1), EndDate = new DateOnly(2026, 12, 31), Status = AssignmentStatusConstants.Active };
        s.Context.Assignment.Add(theirs);
        await s.Context.SaveChangesAsync();

        await Assert.ThrowsAsync<RequestValidationException>(() => clocks.Punch(new SaveClockPunchModel { Kind = ClockPunchKindConstants.ClockIn, AssignmentId = theirs.Id }));
    }

    [Fact]
    public async Task AnApproverCannotUseTheClock()
    {
        var (s, _, clocks) = await Start();
        using var _s = s;
        s.Harness.SignInAs(s.Approver);

        await Assert.ThrowsAnyAsync<Exception>(() => clocks.Status());
    }

    [Fact]
    public async Task ClockOut_FillsInTheRowTheTemplateMade_InsteadOfAddingASecond()
    {
        var (s, clock, clocks) = await Start();
        using var _ = s;
        var timesheet = await s.Harness.Get<ITimesheetService>().Open(new OpenTimesheetModel { AssignmentId = s.Assignment.Id, Date = new LocalDate(2026, 10, 14) });
        var planned = await s.Harness.Get<IShiftEntryService>().Add(timesheet.TimesheetId, new SaveShiftEntryModel
        {
            Start = new LocalDateTime(2026, 10, 14, 7, 0), End = new LocalDateTime(2026, 10, 14, 19, 0), UnpaidBreakMinutes = 30, ShiftType = ShiftTypeConstants.Regular, Unit = "ICU",
        });

        await clocks.Punch(In());
        clock.Value = clock.Value.AddHours(11).AddMinutes(45);
        var finished = await clocks.Punch(Out());

        Assert.Equal(planned.ShiftEntryId, finished.ShiftEntry!.ShiftEntryId);
        Assert.Equal(new LocalDateTime(2026, 10, 14, 18, 45), finished.ShiftEntry.End);
        Assert.Equal("ICU", finished.ShiftEntry.Unit);
        Assert.Equal(1, await s.Context.ShiftEntry.CountAsync());
    }

    [Fact]
    public async Task ASecondSessionTheSameDay_IsASecondShift()
    {
        var (s, clock, clocks) = await Start();
        using var _ = s;
        await clocks.Punch(In());
        clock.Value = clock.Value.AddHours(4);
        await clocks.Punch(Out());
        clock.Value = clock.Value.AddHours(1);
        await clocks.Punch(In());
        clock.Value = clock.Value.AddHours(3);
        await clocks.Punch(Out());

        Assert.Equal(2, await s.Context.ShiftEntry.CountAsync());
    }

    [Fact]
    public async Task ClockOut_OverlappingARecordedShift_IsRefusedAndLeavesTheSessionOpen()
    {
        var (s, clock, clocks) = await Start();
        using var _ = s;
        var timesheet = await s.Harness.Get<ITimesheetService>().Open(new OpenTimesheetModel { AssignmentId = s.Assignment.Id, Date = new LocalDate(2026, 10, 14) });
        await s.Harness.Get<IShiftEntryService>().Add(timesheet.TimesheetId, new SaveShiftEntryModel
        {
            Start = new LocalDateTime(2026, 10, 14, 10, 0), End = new LocalDateTime(2026, 10, 14, 11, 0), ShiftType = ShiftTypeConstants.Regular,
        });
        await clocks.Punch(In());
        clock.Value = clock.Value.AddHours(8);

        await Assert.ThrowsAsync<RequestValidationException>(() => clocks.Punch(Out()));

        Assert.True((await clocks.Status()).IsClockedIn);
        Assert.Equal(1, await s.Context.ShiftEntry.CountAsync());
    }

    [Fact]
    public async Task ClockingIn_OnAWeekThatWasSubmitted_IsRefused()
    {
        var (s, _, clocks) = await Start();
        using var _s = s;
        var timesheet = await s.FilledTimesheet(weekStart: new LocalDate(2026, 10, 12), days: 1);
        await s.Submit(timesheet.TimesheetId);
        s.Harness.SignInAs(s.ClinicianUser);

        await Assert.ThrowsAsync<RequestValidationException>(() => clocks.Punch(In()));

        Assert.Empty(await s.Context.ClockPunch.ToListAsync());
    }

    [Fact]
    public async Task ClockingOut_AfterMoreThanADay_IsRefusedUntilTheSessionIsDiscarded()
    {
        var (s, clock, clocks) = await Start();
        using var _ = s;
        await clocks.Punch(In());
        clock.Value = clock.Value.AddHours(30);

        await Assert.ThrowsAsync<RequestValidationException>(() => clocks.Punch(Out()));
        var after = await clocks.Discard();

        Assert.False(after.IsClockedIn);
        Assert.Empty(await s.Context.ClockPunch.ToListAsync());
        Assert.Empty(await s.Context.ShiftEntry.ToListAsync());
    }

    [Fact]
    public async Task ClockingOut_WithinTheFirstMinute_IsRefused()
    {
        var (s, clock, clocks) = await Start();
        using var _ = s;
        await clocks.Punch(In());
        clock.Value = clock.Value.AddSeconds(20);

        await Assert.ThrowsAsync<RequestValidationException>(() => clocks.Punch(Out()));
    }

    [Fact]
    public async Task Discard_WhenNotClockedIn_IsRefused()
    {
        var (s, _, clocks) = await Start();
        using var _s = s;

        await Assert.ThrowsAsync<RequestValidationException>(() => clocks.Discard());
    }

    // ---- geofence ----

    private static async Task GiveCoordinates(Scenario s, int meters = 300)
    {
        var facility = await s.Context.Facility.FirstAsync(x => x.Id == s.Facility.Id);
        facility.Latitude = Lat;
        facility.Longitude = Lon;
        facility.GeofenceMeters = meters;
        await s.Context.SaveChangesAsync();
    }

    [Fact]
    public async Task APunchInsideTheFence_IsInside()
    {
        var (s, _, clocks) = await Start();
        using var _s = s;
        await GiveCoordinates(s);

        var status = await clocks.Punch(In(Lat + 0.0005m, Lon));

        Assert.Equal(ClockLocationConstants.Inside, status.LastPunch!.LocationStatus);
        Assert.False(status.LastPunch.OutsideFence);
        Assert.InRange(status.LastPunch.DistanceMeters!.Value, 40, 70);
    }

    [Fact]
    public async Task APunchOutsideTheFence_IsKeptAndFlagged()
    {
        var (s, _, clocks) = await Start();
        using var _s = s;
        await GiveCoordinates(s);

        var status = await clocks.Punch(In(FarLat, Lon));

        Assert.True(status.IsClockedIn);
        Assert.Equal(ClockLocationConstants.Outside, status.LastPunch!.LocationStatus);
        Assert.True(status.LastPunch.OutsideFence);
        Assert.InRange(status.LastPunch.DistanceMeters!.Value, 1000, 1200);
    }

    [Fact]
    public async Task APunchWithoutAPosition_IsLocationNotShared()
    {
        var (s, _, clocks) = await Start();
        using var _s = s;
        await GiveCoordinates(s);

        var status = await clocks.Punch(In());

        Assert.Equal(ClockLocationConstants.NotShared, status.LastPunch!.LocationStatus);
        Assert.Null(status.LastPunch.Latitude);
    }

    [Fact]
    public async Task AFacilityWithNoCoordinates_HasNoGeofence()
    {
        var (s, _, clocks) = await Start();
        using var _s = s;

        var status = await clocks.Punch(In(Lat, Lon));

        Assert.Equal(ClockLocationConstants.NoGeofence, status.LastPunch!.LocationStatus);
        Assert.Equal(Lat, status.LastPunch.Latitude);
    }

    [Fact]
    public async Task AWiderFence_AcceptsTheSamePointAsInside()
    {
        var (s, _, clocks) = await Start();
        using var _s = s;
        await GiveCoordinates(s, meters: 2000);

        var status = await clocks.Punch(In(FarLat, Lon));

        Assert.Equal(ClockLocationConstants.Inside, status.LastPunch!.LocationStatus);
    }

    [Fact]
    public async Task ListPunches_ShowsTheWeeksPunchesToTheApprover_OnceSubmitted()
    {
        var (s, clock, clocks) = await Start();
        using var _s = s;
        await GiveCoordinates(s);
        await clocks.Punch(In(FarLat, Lon));
        clock.Value = clock.Value.AddHours(8);
        var finished = await clocks.Punch(Out());
        await s.Submit(finished.ShiftEntry!.TimesheetId);

        s.Harness.SignInAs(s.Approver);
        var punches = await clocks.ListPunches(finished.ShiftEntry.TimesheetId);

        Assert.Equal([ClockPunchKindConstants.ClockIn, ClockPunchKindConstants.ClockOut], punches.Select(x => x.Kind).ToArray());
        Assert.True(punches[0].OutsideFence);
        Assert.Equal(new LocalDateTime(2026, 10, 14, 7, 0), punches[0].PunchedLocal);
    }

    [Fact]
    public async Task ListPunches_OfAnotherFacilitysTimesheet_IsNotFound()
    {
        var (s, _, clocks) = await Start();
        using var _s = s;
        var timesheet = await s.FilledTimesheet(days: 1);
        await s.Submit(timesheet.TimesheetId);

        s.Harness.SignInAs(s.OtherApprover);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => clocks.ListPunches(timesheet.TimesheetId));
    }

    [Fact]
    public void Distance_IsRoughlyOneAndAFifthKilometersPerHundredthOfADegreeOfLatitude()
    {
        var meters = ClockRules.DistanceMeters(41.0, -87.0, 41.01, -87.0);

        Assert.InRange(meters, 1100, 1120);
    }

    [Fact]
    public void ThePunchModel_RefusesAHalfPosition()
    {
        var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
        var model = new SaveClockPunchModel { Kind = ClockPunchKindConstants.ClockIn, Latitude = 41m };

        var valid = System.ComponentModel.DataAnnotations.Validator.TryValidateObject(model, new System.ComponentModel.DataAnnotations.ValidationContext(model), results, true);

        Assert.False(valid);
        Assert.Contains(results, x => x.MemberNames.Contains(nameof(SaveClockPunchModel.Longitude)));
    }

    // ---- facility geocoder ----

    private static SaveFacilityModel NewFacility(decimal? lat = null, decimal? lon = null) => new()
    {
        Name = "Harbor", TimeZoneId = "America/Chicago", PostalCode = "60601-1234", State = "IL", Latitude = lat, Longitude = lon,
    };

    [Fact]
    public async Task CreatingAFacility_LooksUpTheCoordinatesFromTheZip()
    {
        var lookup = new FixedLookup(new GeocodedPoint(41.8858, -87.6181));
        var (s, _, _) = await Start(lookup);
        using var _s = s;
        s.Harness.SignInAs(s.Admin);

        var created = await s.Harness.Get<IFacilityService>().Create(NewFacility());

        Assert.Equal(41.8858m, created.Latitude);
        Assert.Equal(-87.6181m, created.Longitude);
        Assert.Equal(300, created.GeofenceMeters);
    }

    [Fact]
    public async Task CreatingAFacility_WithTypedCoordinates_KeepsThemAndSkipsTheLookup()
    {
        var lookup = new FixedLookup(new GeocodedPoint(1, 1));
        var (s, _, _) = await Start(lookup);
        using var _s = s;
        s.Harness.SignInAs(s.Admin);

        var created = await s.Harness.Get<IFacilityService>().Create(NewFacility(Lat, Lon));

        Assert.Equal(Lat, created.Latitude);
        Assert.Equal(0, lookup.Calls);
    }

    [Fact]
    public async Task CreatingAFacility_WithNoLookupConfigured_LeavesTheCoordinatesEmpty()
    {
        var (s, _, _) = await Start();
        using var _s = s;
        s.Harness.SignInAs(s.Admin);

        var created = await s.Harness.Get<IFacilityService>().Create(NewFacility());

        Assert.Null(created.Latitude);
        Assert.Null(created.Longitude);
    }

    [Fact]
    public async Task CreatingAFacility_WithOnlyALatitude_IsRefused()
    {
        var (s, _, _) = await Start();
        using var _s = s;
        s.Harness.SignInAs(s.Admin);

        await Assert.ThrowsAnyAsync<Exception>(() => s.Harness.Get<IFacilityService>().Create(NewFacility(lat: Lat)));
    }

    [Theory]
    [InlineData("60601", "60601")]
    [InlineData("60601-1234", "60601")]
    [InlineData(" 60601 ", "60601")]
    [InlineData("6060", null)]
    [InlineData("ABCDE", null)]
    [InlineData(null, null)]
    public void ZipOf_TakesTheFirstFiveDigits(string? postalCode, string? expected)
        => Assert.Equal(expected, FacilityGeocoder.ZipOf(postalCode));

    // ---- reminders ----

    private static async Task OptInToTexts(Scenario s)
    {
        var user = await s.Context.AppUser.FirstAsync(x => x.Id == s.ClinicianUser.Id);
        user.PhoneE164 = "+12025550143";
        user.SmsOptInTimestamp = ServiceHarness.Now;
        await s.Context.SaveChangesAsync();
    }

    private static ClockReminderJob Job(Scenario s) => ActivatorUtilities.CreateInstance<ClockReminderJob>(s.Harness.Get<IServiceProvider>());

    [Fact]
    public async Task AForgottenClockOut_IsRemindedOnce()
    {
        var (s, clock, clocks) = await Start();
        using var _ = s;
        await OptInToTexts(s);
        await clocks.Punch(In());
        clock.Value = clock.Value.AddHours(15);

        await Job(s).Process();
        await Job(s).Process();

        var message = await s.Context.NotificationMessage.SingleAsync(x => x.Kind == NotificationKindConstants.ClockInReminder);
        Assert.Equal(NotificationChannelConstants.Sms, message.Channel);
        Assert.Contains("still clocked in", message.Subject, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Lakeside", message.TextBody);
    }

    [Fact]
    public async Task ASessionUnderTheLimit_IsNotReminded()
    {
        var (s, clock, clocks) = await Start();
        using var _ = s;
        await OptInToTexts(s);
        await clocks.Punch(In());
        clock.Value = clock.Value.AddHours(10);

        await Job(s).Process();

        Assert.Empty(await s.Context.NotificationMessage.Where(x => x.Kind == NotificationKindConstants.ClockInReminder).ToListAsync());
    }

    [Fact]
    public async Task AClinicianWhoNeverOptedInToTexts_IsNotTexted()
    {
        var (s, clock, clocks) = await Start();
        using var _ = s;
        await clocks.Punch(In());
        clock.Value = clock.Value.AddHours(15);

        await Job(s).Process();

        Assert.Empty(await s.Context.NotificationMessage.Where(x => x.Kind == NotificationKindConstants.ClockInReminder).ToListAsync());
    }

    [Fact]
    public async Task AShiftThatStartedWithNoPunch_IsRemindedWhenTheAssignmentUsesTemplates()
    {
        var (s, clock, _) = await Start();
        using var _s = s;
        await OptInToTexts(s);
        s.Context.ShiftTemplate.Add(new ShiftTemplate { AssignmentId = s.Assignment.Id, Name = "Days", StartMinute = 7 * 60, DurationMinutes = 12 * 60, UnpaidBreakMinutes = 30 });
        await s.Context.SaveChangesAsync();
        var timesheet = await s.Harness.Get<ITimesheetService>().Open(new OpenTimesheetModel { AssignmentId = s.Assignment.Id, Date = new LocalDate(2026, 10, 14) });
        await s.Harness.Get<IShiftEntryService>().Add(timesheet.TimesheetId, new SaveShiftEntryModel
        {
            Start = new LocalDateTime(2026, 10, 14, 7, 0), End = new LocalDateTime(2026, 10, 14, 19, 0), ShiftType = ShiftTypeConstants.Regular,
        });
        clock.Value = ServiceHarness.Now.AddMinutes(35);

        await Job(s).Process();
        clock.Value = clock.Value.AddMinutes(15);
        await Job(s).Process();

        var message = await s.Context.NotificationMessage.SingleAsync(x => x.Kind == NotificationKindConstants.ClockInReminder);
        Assert.Contains("7:00 AM", message.TextBody);
    }

    [Fact]
    public async Task AShiftThatWasClockedInTo_IsNotReminded()
    {
        var (s, clock, clocks) = await Start();
        using var _ = s;
        await OptInToTexts(s);
        s.Context.ShiftTemplate.Add(new ShiftTemplate { AssignmentId = s.Assignment.Id, Name = "Days", StartMinute = 7 * 60, DurationMinutes = 12 * 60, UnpaidBreakMinutes = 30 });
        await s.Context.SaveChangesAsync();
        var timesheet = await s.Harness.Get<ITimesheetService>().Open(new OpenTimesheetModel { AssignmentId = s.Assignment.Id, Date = new LocalDate(2026, 10, 14) });
        await s.Harness.Get<IShiftEntryService>().Add(timesheet.TimesheetId, new SaveShiftEntryModel
        {
            Start = new LocalDateTime(2026, 10, 14, 7, 0), End = new LocalDateTime(2026, 10, 14, 19, 0), ShiftType = ShiftTypeConstants.Regular,
        });
        await clocks.Punch(In());
        clock.Value = ServiceHarness.Now.AddMinutes(35);

        await Job(s).Process();

        Assert.Empty(await s.Context.NotificationMessage.Where(x => x.Kind == NotificationKindConstants.ClockInReminder).ToListAsync());
    }

    [Fact]
    public async Task AShiftOnAnAssignmentWithoutTemplates_IsNotReminded()
    {
        var (s, clock, _) = await Start();
        using var _s = s;
        await OptInToTexts(s);
        var timesheet = await s.Harness.Get<ITimesheetService>().Open(new OpenTimesheetModel { AssignmentId = s.Assignment.Id, Date = new LocalDate(2026, 10, 14) });
        await s.Harness.Get<IShiftEntryService>().Add(timesheet.TimesheetId, new SaveShiftEntryModel
        {
            Start = new LocalDateTime(2026, 10, 14, 7, 0), End = new LocalDateTime(2026, 10, 14, 19, 0), ShiftType = ShiftTypeConstants.Regular,
        });
        clock.Value = ServiceHarness.Now.AddMinutes(35);

        await Job(s).Process();

        Assert.Empty(await s.Context.NotificationMessage.Where(x => x.Kind == NotificationKindConstants.ClockInReminder).ToListAsync());
    }
}
