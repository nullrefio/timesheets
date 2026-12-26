using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Flag.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Flag.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Flag.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>Anomaly flags on a timesheet (Step 40): when they are written, who sees them, acknowledging, and the Flagged filter.</summary>
public class FlagTests
{
    private static async Task<Guid> Submitted(Scenario s, int days = 3, int hours = 8)
    {
        var id = (await s.FilledTimesheet(days, hours: hours)).TimesheetId;
        await s.Submit(id);
        return id;
    }

    private static Task<List<TimesheetFlagModel>> Flags(Scenario s, Guid id) => s.Harness.Get<IFlagService>().List(id);

    [Fact]
    public async Task Submitting_WritesAFlagForEachUnusualThing_AndTheApproverSeesThem()
    {
        using var s = await Scenario.Create();
        var id = await Submitted(s);   // 8 hour shifts with no unpaid break
        s.Harness.SignInAs(s.Approver);

        var flags = await Flags(s, id);

        Assert.Equal(3, flags.Count);
        Assert.All(flags, f => Assert.Equal(TimesheetFlagKindConstants.NoBreak, f.Kind));
        Assert.All(flags, f => Assert.False(f.IsAcknowledged));
        Assert.All(flags, f => Assert.NotNull(f.ShiftEntryId));
    }

    [Fact]
    public async Task AClinician_CannotSeeFlags_AndAnApproverElsewhereCannotEither()
    {
        using var s = await Scenario.Create();
        var id = await Submitted(s);

        s.Harness.SignInAs(s.ClinicianUser);
        await Assert.ThrowsAsync<ForbiddenException>(() => Flags(s, id));

        s.Harness.SignInAs(s.OtherApprover);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Flags(s, id));
    }

    [Fact]
    public async Task Acknowledging_RecordsWhoWhenAndTheNote_AndKeepsTheFirstAcknowledgement()
    {
        using var s = await Scenario.Create();
        var id = await Submitted(s, days: 1);
        s.Harness.SignInAs(s.Approver);
        var flag = (await Flags(s, id)).Single();

        var done = await s.Harness.Get<IFlagService>().Acknowledge(id, flag.FlagId, new SaveFlagAcknowledgementModel { Note = "  Confirmed with the unit manager.  " });

        Assert.True(done.IsAcknowledged);
        Assert.Equal(s.Approver.DisplayName, done.AcknowledgedByName);
        Assert.Equal("Confirmed with the unit manager.", done.Note);
        Assert.NotNull(done.AcknowledgedUtc);

        s.Harness.SignInAs(s.Admin);
        var again = await s.Harness.Get<IFlagService>().Acknowledge(id, flag.FlagId, new SaveFlagAcknowledgementModel { Note = "second" });
        Assert.Equal(s.Approver.DisplayName, again.AcknowledgedByName);
        Assert.Equal("Confirmed with the unit manager.", again.Note);
    }

    [Fact]
    public async Task OnlyAnApproverOrStaffWithTheRight_CanAcknowledge()
    {
        using var s = await Scenario.Create();
        var id = await Submitted(s, days: 1);
        s.Harness.SignInAs(s.Approver);
        var flag = (await Flags(s, id)).Single();

        s.Harness.SignInAs(s.Billing);
        await Assert.ThrowsAsync<ForbiddenException>(() => s.Harness.Get<IFlagService>().Acknowledge(id, flag.FlagId, new SaveFlagAcknowledgementModel()));
        s.Harness.SignInAs(s.ClinicianUser);
        await Assert.ThrowsAsync<ForbiddenException>(() => s.Harness.Get<IFlagService>().Acknowledge(id, flag.FlagId, new SaveFlagAcknowledgementModel()));
    }

    [Fact]
    public async Task ARefresh_KeepsAnAcknowledgement_WhileTheSituationRemains_AndDropsTheFlagWhenItIsGone()
    {
        using var s = await Scenario.Create();
        var id = await Submitted(s, days: 2);
        s.Harness.SignInAs(s.Approver);
        var service = s.Harness.Get<IFlagService>();
        var first = (await Flags(s, id)).First();
        await service.Acknowledge(id, first.FlagId, new SaveFlagAcknowledgementModel { Note = "ok" });

        await s.Harness.Get<ITimesheetFlagger>().Refresh(id);
        var after = await Flags(s, id);
        Assert.Equal(2, after.Count);
        Assert.True(after.Single(x => x.FlagId == first.FlagId).IsAcknowledged);

        // Give that shift a break: the situation is gone, so is the flag.
        var entry = await s.Context.ShiftEntry.FirstAsync(x => x.Id == first.ShiftEntryId);
        entry.UnpaidBreakMinutes = 30;
        await s.Context.SaveChangesAsync();
        await s.Harness.Get<ITimesheetFlagger>().Refresh(id);

        var final = await Flags(s, id);
        Assert.Single(final);
        Assert.DoesNotContain(final, x => x.FlagId == first.FlagId);
    }

    [Fact]
    public async Task ApprovingRecalculates_AndStillShowsTheFlags()
    {
        using var s = await Scenario.Create();
        var id = await Submitted(s, days: 2);
        s.Harness.SignInAs(s.Approver);

        await s.Harness.Get<IApprovalService>().Approve(id, s.Approval);

        Assert.Equal(2, (await Flags(s, id)).Count);
    }

    [Fact]
    public async Task AShiftOverlappingAnotherAssignmentOfTheSameClinician_IsAnAlert()
    {
        using var s = await Scenario.Create();
        var id = (await s.FilledTimesheet(1, hours: 8)).TimesheetId;
        var mine = await s.Context.ShiftEntry.FirstAsync(x => x.TimesheetId == id);
        var other = new Assignment
        {
            ClinicianId = s.Clinician.Id, FacilityId = s.OtherFacility.Id, StartDate = new DateOnly(2026, 9, 1), EndDate = new DateOnly(2026, 12, 31),
            Status = AssignmentStatusConstants.Active, Title = "Second job",
        };
        s.Context.Assignment.Add(other);
        var sheet = new Timesheet { AssignmentId = other.Id, WeekStart = new DateOnly(2026, 10, 5), Status = TimesheetStatusConstants.Draft };
        s.Context.Timesheet.Add(sheet);
        var start = mine.StartTimestamp.AddHours(4);
        s.Context.ShiftEntry.Add(new ShiftEntry { TimesheetId = sheet.Id, StartTimestamp = start, EndTimestamp = start.AddHours(6), UnpaidBreakMinutes = 30 });
        await s.Context.SaveChangesAsync();
        await s.Submit(id);
        s.Harness.SignInAs(s.Approver);

        var alert = Assert.Single(await Flags(s, id), x => x.Kind == TimesheetFlagKindConstants.OverlapsOtherAssignment);
        Assert.Equal(FlagSeverityConstants.Alert, alert.Severity);
        Assert.Contains("Elsewhere", alert.Message);
        Assert.Equal(FlagSeverityConstants.Alert, (await Flags(s, id)).First().Severity);
    }

    [Fact]
    public async Task AClearedCredentialGate_LeavesANote()
    {
        using var s = await Scenario.Create();
        var id = await Submitted(s, days: 1);
        s.Context.ApprovalEvent.Add(new ApprovalEvent
        {
            TimesheetId = id, EventType = ApprovalEventTypeConstants.CredentialOverride, OccurredTimestamp = ServiceHarness.Now, ActorName = "Admin", Reason = "Renewal is in the mail",
        });
        await s.Context.SaveChangesAsync();

        await s.Harness.Get<ITimesheetFlagger>().Refresh(id);
        s.Harness.SignInAs(s.Approver);

        Assert.Contains(await Flags(s, id), x => x.Kind == TimesheetFlagKindConstants.CredentialOverride && x.Severity == FlagSeverityConstants.Info);
    }

    [Fact]
    public async Task TheFlaggedFilter_SelectsTimesheetsWithAnOpenFlag_AndTheListCarriesTheCounts()
    {
        using var s = await Scenario.Create();
        var flagged = await Submitted(s, days: 1);
        var clean = (await s.FilledTimesheet(1, Scenario.Monday.PlusWeeks(-1))).TimesheetId;
        foreach (var entry in await s.Context.ShiftEntry.Where(x => x.TimesheetId == clean).ToListAsync())
            entry.UnpaidBreakMinutes = 30;
        await s.Context.SaveChangesAsync();
        await s.Submit(clean);
        s.Harness.SignInAs(s.Admin);
        var timesheets = s.Harness.Get<ITimesheetService>();

        var only = (await timesheets.List(new TimesheetQueryModel { Flagged = true })).Items;
        var rest = (await timesheets.List(new TimesheetQueryModel { Flagged = false })).Items;

        Assert.Equal([flagged], only.Select(x => x.TimesheetId));
        Assert.Equal([clean], rest.Select(x => x.TimesheetId));
        Assert.Equal(1, only[0].OpenFlagCount);
        Assert.Equal(FlagSeverityConstants.Warning, only[0].TopFlagSeverity);
        Assert.Equal(0, rest[0].OpenFlagCount);
        Assert.Null(rest[0].TopFlagSeverity);

        var flag = (await Flags(s, flagged)).Single();
        await s.Harness.Get<IFlagService>().Acknowledge(flagged, flag.FlagId, new SaveFlagAcknowledgementModel());
        Assert.Empty((await timesheets.List(new TimesheetQueryModel { Flagged = true })).Items);

        var board = await timesheets.Board(new TimesheetBoardQueryModel { Flagged = false });
        Assert.Equal(2, board.Columns.Sum(c => c.Count));
    }
}
