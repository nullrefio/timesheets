using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Assignment.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Assignment.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.OvertimeRule.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>Step 36: the preset catalog, state defaults, the rule-change history, the 8/80 period and the Nevada wage comparison.</summary>
public class OvertimeRuleTests
{
    private static SaveAssignmentModel Save(Scenario s, OvertimeRuleConstants rule, string? reason = null, LocalDate? anchor = null, Facility? facility = null) => new()
    {
        ClinicianId = s.Clinician.Id,
        FacilityId = (facility ?? s.Facility).Id,
        StartDate = new LocalDate(2026, 11, 2),
        EndDate = new LocalDate(2027, 1, 29),
        OvertimeRule = rule,
        OvertimeRuleReason = reason,
        PeriodAnchorDate = anchor,
        Status = AssignmentStatusConstants.Draft,
        Title = "Locum RN",
    };

    private static async Task<Facility> InState(Scenario s, string state)
    {
        var facility = new Facility { Name = "In " + state, TimeZoneId = "America/Chicago", WeekStartDay = DayOfWeekConstants.Monday, State = state };
        s.Context.Facility.Add(facility);
        await s.Context.SaveChangesAsync();
        return facility;
    }

    [Fact]
    public async Task Catalog_ListsEveryPreset_WithoutSigningIn()
    {
        using var s = await Scenario.Create();

        var rules = await s.Harness.Get<IOvertimeRuleService>().List();

        Assert.Equal(7, rules.Count);
        Assert.All(rules, r =>
        {
            Assert.NotEmpty(r.Name);
            Assert.NotEmpty(r.Thresholds);
            Assert.NotEmpty(r.Example.Result);
        });
        Assert.True(rules.Single(r => r.Rule == OvertimeRuleConstants.EightEighty).NeedsPeriodAnchor);
        Assert.True(rules.Single(r => r.Rule == OvertimeRuleConstants.NevadaDaily).NeedsMinimumWage);
    }

    [Theory]
    [InlineData("CA", OvertimeRuleConstants.CaliforniaDaily)]
    [InlineData("ak", OvertimeRuleConstants.AlaskaDaily)]
    [InlineData("CO", OvertimeRuleConstants.ColoradoDaily)]
    [InlineData("NV", OvertimeRuleConstants.NevadaDaily)]
    [InlineData("TX", OvertimeRuleConstants.Weekly40)]
    [InlineData(null, OvertimeRuleConstants.Weekly40)]
    public async Task Default_FollowsTheFacilityState(string? state, OvertimeRuleConstants expected)
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Admin);

        var result = await s.Harness.Get<IOvertimeRuleService>().Default(state);

        Assert.Equal(expected, result.Rule);
        Assert.NotEmpty(result.Reason);
    }

    [Fact]
    public async Task Default_ForAlaska_MentionsTheHospitalExemption_AndAStateWithNoRuleSaysFederal()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Admin);
        var service = s.Harness.Get<IOvertimeRuleService>();

        Assert.Contains("hospital", (await service.Default("AK")).Reason);
        Assert.Contains("federal", (await service.Default("TX")).Reason);
    }

    [Fact]
    public async Task Default_ARowInTheTableReplacesTheBuiltInRule()
    {
        using var s = await Scenario.Create();
        s.Context.StateOvertimeDefault.Add(new StateOvertimeDefault { State = "AK", Rule = OvertimeRuleConstants.Weekly40, Note = "Hospital clinicians here are exempt from the daily rule." });
        await s.Context.SaveChangesAsync();
        s.Harness.SignInAs(s.Admin);

        var result = await s.Harness.Get<IOvertimeRuleService>().Default("AK");

        Assert.Equal(OvertimeRuleConstants.Weekly40, result.Rule);
        Assert.Contains("exempt", result.Reason);
    }

    [Fact]
    public async Task Create_RecordsWhetherTheStateDefaultWasKept()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Admin);
        var california = await InState(s, "CA");
        var service = s.Harness.Get<IAssignmentService>();

        var kept = await service.Create(Save(s, OvertimeRuleConstants.CaliforniaDaily, facility: california));
        var overridden = await service.Create(Save(s, OvertimeRuleConstants.Weekly40, "Per the contract.", facility: california));

        var keptHistory = await service.OvertimeHistory(kept.AssignmentId);
        var overriddenHistory = await service.OvertimeHistory(overridden.AssignmentId);
        Assert.Contains("Facility default for CA", keptHistory.Single().Reason);
        Assert.Equal(OvertimeRuleConstants.Unknown, keptHistory.Single().FromRule);
        Assert.Contains("instead of the CA default", overriddenHistory.Single().Reason);
        Assert.Contains("Per the contract.", overriddenHistory.Single().Reason);
    }

    [Fact]
    public async Task Update_ChangingTheRule_NeedsAReason_AndIsAllowedAfterTimesheetsExist()
    {
        using var s = await Scenario.Create(OvertimeRuleConstants.Weekly40);
        await s.FilledTimesheet(days: 2);
        s.Harness.SignInAs(s.Admin);
        var service = s.Harness.Get<IAssignmentService>();
        var model = Save(s, OvertimeRuleConstants.Weekly40);

        var unchanged = await service.Update(s.Assignment.Id, model);
        model.OvertimeRule = OvertimeRuleConstants.AlaskaDaily;
        var noReason = await Assert.ThrowsAsync<RequestValidationException>(() => service.Update(s.Assignment.Id, model));
        model.OvertimeRuleReason = "Moved to the Anchorage contract.";
        var changed = await service.Update(s.Assignment.Id, model);

        Assert.Equal(OvertimeRuleConstants.Weekly40, unchanged.OvertimeRule);
        Assert.Contains("OvertimeRuleReason", noReason.Errors!.Keys);
        Assert.Equal(OvertimeRuleConstants.AlaskaDaily, changed.OvertimeRule);
        var history = await service.OvertimeHistory(s.Assignment.Id);
        var row = Assert.Single(history);
        Assert.Equal(OvertimeRuleConstants.Weekly40, row.FromRule);
        Assert.Equal(OvertimeRuleConstants.AlaskaDaily, row.ToRule);
        Assert.Equal("Moved to the Anchorage contract.", row.Reason);
        Assert.Equal("Admin", row.ChangedByName);
    }

    [Fact]
    public async Task EightEighty_NeedsTheStartOfThePeriod_OnTheFirstDayOfAFacilityWeek()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Admin);
        var service = s.Harness.Get<IAssignmentService>();

        var missing = await Assert.ThrowsAsync<RequestValidationException>(() => service.Create(Save(s, OvertimeRuleConstants.EightEighty)));
        var midWeek = await Assert.ThrowsAsync<RequestValidationException>(() => service.Create(Save(s, OvertimeRuleConstants.EightEighty, anchor: new LocalDate(2026, 11, 4))));
        var created = await service.Create(Save(s, OvertimeRuleConstants.EightEighty, anchor: new LocalDate(2026, 11, 2)));
        var ignored = await service.Create(Save(s, OvertimeRuleConstants.Weekly40, anchor: new LocalDate(2026, 11, 4)));

        Assert.Contains("PeriodAnchorDate", missing.Errors!.Keys);
        Assert.Contains("PeriodAnchorDate", midWeek.Errors!.Keys);
        Assert.Equal(new LocalDate(2026, 11, 2), created.PeriodAnchorDate);
        Assert.Null(ignored.PeriodAnchorDate);
    }

    [Fact]
    public async Task EightEighty_SecondWeekStartsWithTheRegularHoursOfTheFirst()
    {
        // Week 1 (Mon 28 Sep): 5 x 8 h = 40 regular. Week 2 (Mon 5 Oct): 6 x 8 h = 48 regular. 88 h in the period: 8 h over 80.
        using var s = await Scenario.Create(OvertimeRuleConstants.EightEighty);
        s.Assignment.PeriodAnchorDate = new DateOnly(2026, 9, 28);
        await s.Context.SaveChangesAsync();

        var first = await s.ApprovedWeek(days: 5, weekStart: new LocalDate(2026, 9, 28));
        var second = await s.ApprovedWeek(days: 6, weekStart: Scenario.Monday);

        var firstLines = await s.Context.CalculatedLine.AsNoTracking().Where(x => x.TimesheetId == first).ToListAsync();
        var secondLines = await s.Context.CalculatedLine.AsNoTracking().Where(x => x.TimesheetId == second).ToListAsync();
        Assert.Equal(2400, firstLines.Where(x => x.RateType == RateTypeConstants.Regular).Sum(x => x.Minutes));
        Assert.DoesNotContain(firstLines, x => x.RateType == RateTypeConstants.Overtime);
        Assert.Equal(2400, secondLines.Where(x => x.RateType == RateTypeConstants.Regular).Sum(x => x.Minutes));
        Assert.Equal(480, secondLines.Where(x => x.RateType == RateTypeConstants.Overtime).Sum(x => x.Minutes));
    }

    [Fact]
    public async Task EightEighty_WithoutAnAnchor_RefusesToCalculate()
    {
        using var s = await Scenario.Create(OvertimeRuleConstants.EightEighty);
        var timesheet = await s.FilledTimesheet(days: 1);
        await s.Submit(timesheet.TimesheetId);
        s.Harness.SignInAs(s.Approver);

        var ex = await Assert.ThrowsAsync<RequestValidationException>(
            () => s.Harness.Get<Features.Approval.Services.IApprovalService>().Approve(timesheet.TimesheetId, s.Approval));

        Assert.Contains("14-day period", ex.Errors!.Values.SelectMany(x => x).First().Message);
    }

    [Fact]
    public async Task Nevada_ComparesThePayRateWithOneAndAHalfTimesTheMinimumWage()
    {
        // 4 x 10 h = 40 h. At $50 an hour (above 1.5 x $12) only the weekly rule applies, so no overtime. A setting of $40 puts the rate under $60, so the daily rule applies.
        using var above = await Scenario.Create(OvertimeRuleConstants.NevadaDaily);
        var weekAbove = await above.ApprovedWeek(days: 4, hours: 10);

        using var below = await Scenario.Create(OvertimeRuleConstants.NevadaDaily);
        below.Context.OvertimeWageSetting.Add(new OvertimeWageSetting { Key = OvertimeWageSetting.NevadaMinimumWage, EffectiveFrom = new DateOnly(2026, 1, 1), Amount = 40m });
        await below.Context.SaveChangesAsync();
        var weekBelow = await below.ApprovedWeek(days: 4, hours: 10);

        var aboveLines = await above.Context.CalculatedLine.AsNoTracking().Where(x => x.TimesheetId == weekAbove).ToListAsync();
        var belowLines = await below.Context.CalculatedLine.AsNoTracking().Where(x => x.TimesheetId == weekBelow).ToListAsync();
        Assert.DoesNotContain(aboveLines, x => x.RateType == RateTypeConstants.Overtime);
        Assert.Equal(480, belowLines.Where(x => x.RateType == RateTypeConstants.Overtime).Sum(x => x.Minutes));
    }
}
