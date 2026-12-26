using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PlacementImport.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PlacementImport.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftTemplate.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftTemplate.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftTemplate.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>Step 31: the week grid's bulk save, copy last week, shift patterns and the smart defaults.</summary>
public class WeekGridTests
{
    private static SaveShiftEntryModel Row(LocalDate day, int startHour = 8, int hours = 8, int breakMinutes = 0, string? note = null)
    {
        var start = day.At(new LocalTime(startHour, 0));
        return new SaveShiftEntryModel { Start = start, End = start.PlusHours(hours), UnpaidBreakMinutes = breakMinutes, ShiftType = ShiftTypeConstants.Regular, Note = note };
    }

    private static async Task<TimesheetModel> Open(Scenario s, LocalDate week)
    {
        s.Harness.SignInAs(s.ClinicianUser);
        return await s.Harness.Get<ITimesheetService>().Open(new OpenTimesheetModel { AssignmentId = s.Assignment.Id, Date = week });
    }

    private static IShiftEntryService Entries(Scenario s) => s.Harness.Get<IShiftEntryService>();

    // ---- the shift text parser

    [Theory]
    [InlineData("7a-7p", "Days 7a-7p", 420, 720)]
    [InlineData("Days 7am-7pm", "Days 7a-7p", 420, 720)]
    [InlineData("7:30a - 8p", "Days 7:30a-8p", 450, 750)]
    [InlineData("Nights 19:00-07:30", "Nights 7p-7:30a", 1140, 750)]
    [InlineData("0700-1900", "Days 7a-7p", 420, 720)]
    [InlineData("nights 7p to 7a", "Nights 7p-7a", 1140, 720)]
    [InlineData("12a-12p", "Nights 12a-12p", 0, 720)]
    public void Parser_ReadsTheCommonShapes(string text, string name, int startMinute, int duration)
    {
        var parsed = ShiftTextParser.Parse(text);

        Assert.NotNull(parsed);
        Assert.Equal(name, parsed.Name);
        Assert.Equal(startMinute, parsed.StartMinute);
        Assert.Equal(duration, parsed.DurationMinutes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("TBD")]
    [InlineData("7-7")]
    [InlineData("9a-9a")]
    [InlineData("25:00-07:00")]
    [InlineData("13a-2p")]
    public void Parser_LeavesAnythingAmbiguousAlone(string? text) => Assert.Null(ShiftTextParser.Parse(text));

    // ---- bulk save

    [Fact]
    public async Task Bulk_AddsChangesAndDeletesInOneSave()
    {
        // Arrange
        using var s = await Scenario.Create();
        var sheet = await Open(s, Scenario.Monday);
        var keep = await Entries(s).Add(sheet.TimesheetId, Row(Scenario.Monday));
        var drop = await Entries(s).Add(sheet.TimesheetId, Row(Scenario.Monday.PlusDays(1)));

        // Act
        var result = await Entries(s).Bulk(sheet.TimesheetId, new SaveShiftEntriesModel
        {
            Add = [Row(Scenario.Monday.PlusDays(2)), Row(Scenario.Monday.PlusDays(3), breakMinutes: 30)],
            Update = [new SaveShiftEntryItemModel { ShiftEntryId = keep.ShiftEntryId, Entry = Row(Scenario.Monday, hours: 10) }],
            DeleteIds = [drop.ShiftEntryId],
        });

        // Assert
        Assert.Equal(2, result.Added.Count);
        Assert.Single(result.Updated);
        Assert.Equal([drop.ShiftEntryId], result.DeletedIds);
        var saved = await Context(s).ShiftEntry.AsNoTracking().Where(x => x.TimesheetId == sheet.TimesheetId).OrderBy(x => x.StartTimestamp).ToListAsync();
        Assert.Equal(3, saved.Count);
        Assert.Equal(10 * 60 + 8 * 60 + (8 * 60 - 30), saved.Sum(x => (int)(x.EndTimestamp - x.StartTimestamp).TotalMinutes - x.UnpaidBreakMinutes));
        Assert.Equal(10 * 60 + 8 * 60 + 450, (await Context(s).Timesheet.AsNoTracking().SingleAsync(x => x.Id == sheet.TimesheetId)).PaidMinutes);
    }

    [Fact]
    public async Task Bulk_IsAllOrNothing_AndNamesTheRowThatFailed()
    {
        // Arrange
        using var s = await Scenario.Create();
        var sheet = await Open(s, Scenario.Monday);
        await Entries(s).Add(sheet.TimesheetId, Row(Scenario.Monday));

        // Act: the second new row overlaps the shift that is already there
        var error = await Assert.ThrowsAsync<RequestValidationException>(() => Entries(s).Bulk(sheet.TimesheetId, new SaveShiftEntriesModel
        {
            Add = [Row(Scenario.Monday.PlusDays(1)), Row(Scenario.Monday, startHour: 12, hours: 4)],
        }));

        // Assert
        Assert.Contains("Add[1].Start", error.Errors!.Keys);
        Assert.Equal(1, await Context(s).ShiftEntry.CountAsync(x => x.TimesheetId == sheet.TimesheetId));
    }

    [Fact]
    public async Task Bulk_RefusesRowsThatOverlapEachOther()
    {
        using var s = await Scenario.Create();
        var sheet = await Open(s, Scenario.Monday);

        var error = await Assert.ThrowsAsync<RequestValidationException>(() => Entries(s).Bulk(sheet.TimesheetId, new SaveShiftEntriesModel
        {
            Add = [Row(Scenario.Monday, startHour: 8, hours: 8), Row(Scenario.Monday, startHour: 15, hours: 4)],
        }));

        Assert.Contains("Add[1].Start", error.Errors!.Keys);
        Assert.Equal(0, await Context(s).ShiftEntry.CountAsync());
    }

    [Fact]
    public async Task Bulk_LetsARowTakeTheTimeAnotherRowInTheSameSaveGivesUp()
    {
        // Arrange: Monday is full; move it to Tuesday and put a new shift on Monday in the same save
        using var s = await Scenario.Create();
        var sheet = await Open(s, Scenario.Monday);
        var monday = await Entries(s).Add(sheet.TimesheetId, Row(Scenario.Monday));

        // Act
        await Entries(s).Bulk(sheet.TimesheetId, new SaveShiftEntriesModel
        {
            Add = [Row(Scenario.Monday, startHour: 9, hours: 4)],
            Update = [new SaveShiftEntryItemModel { ShiftEntryId = monday.ShiftEntryId, Entry = Row(Scenario.Monday.PlusDays(1)) }],
        });

        // Assert
        Assert.Equal(2, await Context(s).ShiftEntry.CountAsync());
    }

    [Fact]
    public async Task Bulk_RefusesAnOverlapWithAShiftOnAnotherTimesheet()
    {
        // Arrange: Sunday night of last week runs into Monday morning
        using var s = await Scenario.Create();
        var previous = await Open(s, Scenario.Monday.PlusWeeks(-1));
        await Entries(s).Add(previous.TimesheetId, new SaveShiftEntryModel
        {
            Start = Scenario.Monday.PlusDays(-1).At(new LocalTime(19, 0)),
            End = Scenario.Monday.At(new LocalTime(7, 0)),
            ShiftType = ShiftTypeConstants.Regular,
        });
        var sheet = await Open(s, Scenario.Monday);

        // Act + Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => Entries(s).Bulk(sheet.TimesheetId, new SaveShiftEntriesModel { Add = [Row(Scenario.Monday, startHour: 6, hours: 4)] }));
    }

    [Fact]
    public async Task Bulk_RefusesASubmittedWeek_AndAnotherPersonsEntry()
    {
        // Arrange
        using var s = await Scenario.Create();
        var sheet = await s.FilledTimesheet(days: 1);
        await s.Submit(sheet.TimesheetId);

        // Act + Assert: locked once submitted
        await Assert.ThrowsAsync<RequestValidationException>(() => Entries(s).Bulk(sheet.TimesheetId, new SaveShiftEntriesModel { Add = [Row(Scenario.Monday.PlusDays(2))] }));

        // an entry id that is not on this timesheet is a 404, not a hint that it exists elsewhere
        var open = await Open(s, Scenario.Monday.PlusWeeks(1));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Entries(s).Bulk(open.TimesheetId, new SaveShiftEntriesModel { DeleteIds = [Guid.NewGuid()] }));
    }

    [Fact]
    public async Task Bulk_NeedsTheRecordPermission()
    {
        using var s = await Scenario.Create();
        var sheet = await Open(s, Scenario.Monday);
        s.Harness.SignInAs(s.Approver);

        await Assert.ThrowsAsync<ForbiddenException>(() => Entries(s).Bulk(sheet.TimesheetId, new SaveShiftEntriesModel { Add = [Row(Scenario.Monday)] }));
    }

    [Fact]
    public async Task Bulk_ARowWithABadShape_IsNamedByItsPosition()
    {
        using var s = await Scenario.Create();
        var sheet = await Open(s, Scenario.Monday);

        var error = await Assert.ThrowsAsync<RequestValidationException>(() => Entries(s).Bulk(sheet.TimesheetId, new SaveShiftEntriesModel
        {
            Add = [Row(Scenario.Monday), Row(Scenario.Monday.PlusDays(1), hours: 8, breakMinutes: 600)],
        }));

        Assert.Contains("Add[1].UnpaidBreakMinutes", error.Errors!.Keys);
    }

    // ---- copy last week

    [Fact]
    public async Task CopyPrevious_ShiftsTheWeekBySevenDays_AndClearsNotes()
    {
        // Arrange
        using var s = await Scenario.Create();
        var last = await Open(s, Scenario.Monday);
        await Entries(s).Add(last.TimesheetId, Row(Scenario.Monday, breakMinutes: 30, note: "Covered for Dana"));
        await Entries(s).Add(last.TimesheetId, Row(Scenario.Monday.PlusDays(2), hours: 12));
        var thisWeek = await Open(s, Scenario.Monday.PlusWeeks(1));

        // Act
        var result = await Entries(s).CopyPrevious(thisWeek.TimesheetId);

        // Assert
        Assert.Equal(2, result.Copied.Count);
        Assert.Empty(result.Skipped);
        Assert.Equal(Scenario.Monday.PlusDays(7).At(new LocalTime(8, 0)), result.Copied[0].Start);
        Assert.Equal(30, result.Copied[0].UnpaidBreakMinutes);
        Assert.All(result.Copied, x => Assert.Null(x.Note));
        Assert.Equal(Scenario.Monday.PlusDays(9).At(new LocalTime(20, 0)), result.Copied[1].End);
        Assert.Equal(2, await Context(s).ShiftEntry.CountAsync(x => x.TimesheetId == last.TimesheetId));
    }

    [Fact]
    public async Task CopyPrevious_KeepsTheRowsThatFit_AndListsTheOnesThatDoNot()
    {
        // Arrange: this week already has a shift on Tuesday
        using var s = await Scenario.Create();
        var last = await Open(s, Scenario.Monday);
        foreach (var day in new[] { 0, 1, 2 })
            await Entries(s).Add(last.TimesheetId, Row(Scenario.Monday.PlusDays(day)));
        var thisWeek = await Open(s, Scenario.Monday.PlusWeeks(1));
        await Entries(s).Add(thisWeek.TimesheetId, Row(Scenario.Monday.PlusDays(8), startHour: 10, hours: 4));

        // Act
        var result = await Entries(s).CopyPrevious(thisWeek.TimesheetId);

        // Assert
        Assert.Equal(2, result.Copied.Count);
        var skipped = Assert.Single(result.Skipped);
        Assert.Equal(Scenario.Monday.PlusDays(8).At(new LocalTime(8, 0)), skipped.Start);
        Assert.Contains("overlaps", skipped.Reason);
        Assert.Equal(3, await Context(s).ShiftEntry.CountAsync(x => x.TimesheetId == thisWeek.TimesheetId));
    }

    [Fact]
    public async Task CopyPrevious_TwiceCopiesNothingTheSecondTime()
    {
        using var s = await Scenario.Create();
        var last = await Open(s, Scenario.Monday);
        await Entries(s).Add(last.TimesheetId, Row(Scenario.Monday));
        var thisWeek = await Open(s, Scenario.Monday.PlusWeeks(1));

        await Entries(s).CopyPrevious(thisWeek.TimesheetId);
        var again = await Entries(s).CopyPrevious(thisWeek.TimesheetId);

        Assert.Empty(again.Copied);
        Assert.Single(again.Skipped);
        Assert.Equal(1, await Context(s).ShiftEntry.CountAsync(x => x.TimesheetId == thisWeek.TimesheetId));
    }

    [Fact]
    public async Task CopyPrevious_WithNoPreviousWeek_SaysThereWasNothingToCopy()
    {
        using var s = await Scenario.Create();
        var thisWeek = await Open(s, Scenario.Monday);

        var result = await Entries(s).CopyPrevious(thisWeek.TimesheetId);

        Assert.True(result.NothingToCopy);
        Assert.Empty(result.Copied);
    }

    [Fact]
    public async Task CopyPrevious_UsesTheCorrectedShift_AndLeavesVoidedOnesOut()
    {
        // Arrange: Monday was corrected to 09:00-17:00, Tuesday was voided
        using var s = await Scenario.Create();
        var last = await Open(s, Scenario.Monday);
        var monday = await Entries(s).Add(last.TimesheetId, Row(Scenario.Monday));
        var tuesday = await Entries(s).Add(last.TimesheetId, Row(Scenario.Monday.PlusDays(1)));
        await Entries(s).Add(last.TimesheetId, Row(Scenario.Monday.PlusDays(2)));
        var mondayEntity = await Context(s).ShiftEntry.SingleAsync(x => x.Id == monday.ShiftEntryId);
        var tuesdayEntity = await Context(s).ShiftEntry.SingleAsync(x => x.Id == tuesday.ShiftEntryId);
        Context(s).ShiftEntry.Add(new ShiftEntry
        {
            TimesheetId = last.TimesheetId,
            StartTimestamp = mondayEntity.StartTimestamp.AddHours(1),
            EndTimestamp = mondayEntity.EndTimestamp.AddHours(1),
            ShiftType = ShiftTypeConstants.Regular,
            AdjustsEntryId = mondayEntity.Id,
            CorrectionStatus = CorrectionStatusConstants.Approved,
        });
        Context(s).ShiftEntry.Add(new ShiftEntry
        {
            TimesheetId = last.TimesheetId,
            StartTimestamp = tuesdayEntity.StartTimestamp,
            EndTimestamp = tuesdayEntity.EndTimestamp,
            ShiftType = ShiftTypeConstants.Regular,
            AdjustsEntryId = tuesdayEntity.Id,
            IsVoid = true,
            CorrectionStatus = CorrectionStatusConstants.Approved,
        });
        await Context(s).SaveChangesAsync();
        var thisWeek = await Open(s, Scenario.Monday.PlusWeeks(1));

        // Act
        var result = await Entries(s).CopyPrevious(thisWeek.TimesheetId);

        // Assert
        Assert.Equal(2, result.Copied.Count);
        Assert.Equal(Scenario.Monday.PlusDays(7).At(new LocalTime(9, 0)), result.Copied[0].Start);
        Assert.Equal(Scenario.Monday.PlusDays(9).At(new LocalTime(8, 0)), result.Copied[1].Start);
    }

    [Fact]
    public async Task CopyPrevious_KeepsTheWallClockAcrossADaylightSavingChange()
    {
        // Arrange: a Saturday night shift on the night the clocks go back (2026-11-01, Chicago) is 13 hours long; the same night a week later is 12
        using var s = await Scenario.Create();
        var week = new LocalDate(2026, 10, 26);
        var last = await Open(s, week);
        var saturday = new LocalDate(2026, 10, 31);
        var original = await Entries(s).Add(last.TimesheetId, new SaveShiftEntryModel
        {
            Start = saturday.At(new LocalTime(19, 0)),
            End = saturday.PlusDays(1).At(new LocalTime(7, 0)),
            ShiftType = ShiftTypeConstants.Regular,
        });
        var thisWeek = await Open(s, week.PlusWeeks(1));

        // Act
        var result = await Entries(s).CopyPrevious(thisWeek.TimesheetId);

        // Assert
        Assert.Equal(13 * 60, original.PaidMinutes);
        var copy = Assert.Single(result.Copied);
        Assert.Equal(new LocalDate(2026, 11, 7).At(new LocalTime(19, 0)), copy.Start);
        Assert.Equal(new LocalDate(2026, 11, 8).At(new LocalTime(7, 0)), copy.End);
        Assert.Equal(12 * 60, copy.PaidMinutes);
    }

    [Fact]
    public async Task CopyPrevious_AcrossARateChange_IsBilledAtTheNewRate()
    {
        // Arrange: a second rate card starts with the copied week
        using var s = await Scenario.Create();
        var nextCard = new RateCard { AssignmentId = s.Assignment.Id, EffectiveFrom = new DateOnly(2026, 10, 12), Name = "Raise" };
        s.Context.RateCard.Add(nextCard);
        s.Context.RateLine.Add(new RateLine { RateCardId = nextCard.Id, RateType = RateTypeConstants.Regular, PayRate = 60m, BillRate = 80m });
        await s.Context.SaveChangesAsync();
        var first = await s.FilledTimesheet(days: 5);
        var second = await Open(s, Scenario.Monday.PlusWeeks(1));

        // Act
        var result = await Entries(s).CopyPrevious(second.TimesheetId);
        await s.Submit(second.TimesheetId);
        s.Harness.SignInAs(s.Approver);
        await s.Harness.Get<IApprovalService>().Approve(second.TimesheetId, s.Approval);

        // Assert
        Assert.Equal(5, result.Copied.Count);
        var saved = await s.Context.Timesheet.AsNoTracking().SingleAsync(x => x.Id == second.TimesheetId);
        Assert.Equal(40 * 80m, saved.BillTotal);
        Assert.NotEqual(first.TimesheetId, second.TimesheetId);
    }

    // ---- defaults

    [Fact]
    public async Task Open_CarriesTheFacilityBreak_AndTheLastShiftOnTheAssignment()
    {
        // Arrange
        using var s = await Scenario.Create();
        s.Facility.DefaultBreakMinutes = 45;
        await s.Context.SaveChangesAsync();
        var first = await Open(s, Scenario.Monday);
        Assert.Null(first.LastShift);
        await Entries(s).Add(first.TimesheetId, new SaveShiftEntryModel
        {
            Start = Scenario.Monday.At(new LocalTime(19, 0)),
            End = Scenario.Monday.PlusDays(1).At(new LocalTime(7, 30)),
            UnpaidBreakMinutes = 30,
            ShiftType = ShiftTypeConstants.Regular,
            Unit = "ICU",
        });

        // Act
        var next = await Open(s, Scenario.Monday.PlusWeeks(1));

        // Assert
        Assert.Equal(45, next.DefaultBreakMinutes);
        Assert.NotNull(next.LastShift);
        Assert.Equal(19 * 60, next.LastShift.StartMinute);
        Assert.Equal(12 * 60 + 30, next.LastShift.DurationMinutes);
        Assert.Equal(30, next.LastShift.UnpaidBreakMinutes);
        Assert.Equal("ICU", next.LastShift.Unit);
    }

    // ---- shift patterns

    private static SaveShiftTemplateModel Days() => new() { Name = "Days 7a-7p", StartMinute = 420, DurationMinutes = 720, UnpaidBreakMinutes = 30 };

    [Fact]
    public async Task Templates_TheClinicianAndStaffCanManageThem_AndOthersCannot()
    {
        // Arrange
        using var s = await Scenario.Create();
        var service = s.Harness.Get<IShiftTemplateService>();
        s.Harness.SignInAs(s.ClinicianUser);

        // Act
        var created = await service.Create(s.Assignment.Id, Days());
        s.Harness.SignInAs(s.Admin);
        var renamed = await service.Update(s.Assignment.Id, created.ShiftTemplateId, new SaveShiftTemplateModel { Name = "Early days", StartMinute = 360, DurationMinutes = 720, UnpaidBreakMinutes = 30 });
        var listed = await service.List(s.Assignment.Id);

        // Assert
        Assert.Equal("Early days", renamed.Name);
        Assert.Single(listed);
        s.Harness.SignInAs(s.Approver);
        Assert.Single(await service.List(s.Assignment.Id));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.Create(s.Assignment.Id, Days()));
        s.Harness.SignInAs(s.Billing);
        await Assert.ThrowsAsync<ForbiddenException>(() => service.Delete(s.Assignment.Id, created.ShiftTemplateId));
        s.Harness.SignInAs(s.ClinicianUser);
        await service.Delete(s.Assignment.Id, created.ShiftTemplateId);
        Assert.Empty(await service.List(s.Assignment.Id));
    }

    [Fact]
    public async Task Templates_AnotherFacilitysApproverCannotSeeThem()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.ClinicianUser);
        await s.Harness.Get<IShiftTemplateService>().Create(s.Assignment.Id, Days());
        s.Harness.SignInAs(s.OtherApprover);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => s.Harness.Get<IShiftTemplateService>().List(s.Assignment.Id));
    }

    [Fact]
    public async Task Templates_RefuseABreakAsLongAsTheShift_AndTooMany()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.ClinicianUser);
        var service = s.Harness.Get<IShiftTemplateService>();

        await Assert.ThrowsAnyAsync<Exception>(() => service.Create(s.Assignment.Id, new SaveShiftTemplateModel { Name = "Bad", StartMinute = 0, DurationMinutes = 60, UnpaidBreakMinutes = 60 }));
        for (var i = 0; i < ShiftTemplateService.MaxPerAssignment; i++)
            await service.Create(s.Assignment.Id, new SaveShiftTemplateModel { Name = $"Pattern {i}", StartMinute = i * 60, DurationMinutes = 480 });
        await Assert.ThrowsAsync<RequestValidationException>(() => service.Create(s.Assignment.Id, Days()));
    }

    [Fact]
    public async Task Import_SeedsAPatternFromTheShiftText_AndIgnoresText_ThatDoesNotParse()
    {
        // Arrange
        using var s = await Scenario.Create();
        s.Facility.ExternalSource = HirehubSettings.SourceName;
        s.Facility.ExternalReference = "fac-1";
        s.Facility.DefaultBreakMinutes = 60;
        await s.Context.SaveChangesAsync();
        SavePlacementModel Placement(string reference, string? text) => new()
        {
            Source = HirehubSettings.SourceName,
            Reference = reference,
            ClinicianEmail = s.Clinician.Email!,
            FacilityReference = "fac-1",
            StartDate = new LocalDate(2026, 11, 2),
            EndDate = new LocalDate(2027, 1, 29),
            ShiftText = text,
        };

        // Act
        var parsed = await s.Harness.Get<IPlacementImportService>().Import(Placement("a", "Nights 19:00-07:30"));
        var unparsed = await s.Harness.Get<IPlacementImportService>().Import(Placement("b", "flexible"));

        // Assert
        var template = await s.Context.ShiftTemplate.AsNoTracking().SingleAsync(x => x.AssignmentId == parsed.AssignmentId);
        Assert.Equal("Nights 7p-7:30a", template.Name);
        Assert.Equal(1140, template.StartMinute);
        Assert.Equal(750, template.DurationMinutes);
        Assert.Equal(60, template.UnpaidBreakMinutes);
        Assert.False(await s.Context.ShiftTemplate.AnyAsync(x => x.AssignmentId == unparsed.AssignmentId));
    }

    private static DataContext Context(Scenario s) => s.Context;
}
