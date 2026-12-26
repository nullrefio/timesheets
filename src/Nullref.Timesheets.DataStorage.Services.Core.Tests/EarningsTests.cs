using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Earnings.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Layouts;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollExportSetting.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollExportSetting.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollExportSetting.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>The clinician's own earnings page (Step 46). The test clock is Wednesday 2026-10-14.</summary>
public class EarningsTests
{
    private static readonly LocalDate ThisMonday = Scenario.Monday.PlusDays(7); // 2026-10-12

    [Fact]
    public async Task ThisWeek_IsProjectedFromADraft_AndBecomesRealOnceApproved()
    {
        using var s = await Scenario.Create();
        var draft = await s.FilledTimesheet(weekStart: ThisMonday); // 40 h at 50 an hour

        s.Harness.SignInAs(s.ClinicianUser);
        var earnings = s.Harness.Get<IEarningsService>();
        var week = (await earnings.Get()).ThisWeek!;
        Assert.True(week.IsProjection);
        Assert.Equal(2000m, week.Gross);
        Assert.Equal(2400, week.Minutes);
        Assert.Equal(draft.TimesheetId, week.TimesheetId);
        Assert.Equal(0m, (await earnings.Get()).YearToDateGross); // nothing approved yet

        await s.Submit(draft.TimesheetId);
        s.Harness.SignInAs(s.Approver);
        await s.Harness.Get<Features.Approval.Services.IApprovalService>().Approve(draft.TimesheetId, s.Approval);

        s.Harness.SignInAs(s.ClinicianUser);
        var after = await earnings.Get();
        Assert.False(after.ThisWeek!.IsProjection);
        Assert.Equal(2000m, after.ThisWeek.Gross);
        Assert.Equal(2000m, after.YearToDateGross);
    }

    [Fact]
    public async Task ProjectionIncludesOvertime_AndDoesNotStoreAnything()
    {
        using var s = await Scenario.Create(OvertimeRuleConstants.Weekly40);
        await s.FilledTimesheet(days: 5, weekStart: ThisMonday, hours: 9); // 45 h

        s.Harness.SignInAs(s.ClinicianUser);
        var week = (await s.Harness.Get<IEarningsService>().Get()).ThisWeek!;

        Assert.True(week.Gross > 45 * 50m, $"{week.Gross} should carry an overtime premium");
        Assert.Empty(await s.Context.CalculatedLine.ToListAsync());
    }

    [Fact]
    public async Task YearToDate_SplitsByKindOfPay_AndMatchesTheStoredLines()
    {
        using var s = await Scenario.Create(OvertimeRuleConstants.Weekly40);
        await s.ApprovedWeek(days: 5, weekStart: Scenario.Monday, hours: 9);
        await s.ApprovedWeek(weekStart: Scenario.Monday.PlusDays(-7));

        s.Harness.SignInAs(s.ClinicianUser);
        var earnings = await s.Harness.Get<IEarningsService>().Get();

        var stored = await s.Context.CalculatedLine.ToListAsync();
        Assert.Equal(stored.Sum(x => x.PayAmount), earnings.YearToDateGross);
        Assert.Equal(earnings.YearToDateGross, earnings.YearToDate.Sum(x => x.Amount));
        Assert.Equal(RateTypeConstants.Regular, earnings.YearToDate[0].RateType);
        Assert.Contains(earnings.YearToDate, x => x.RateType == RateTypeConstants.Overtime && x.Minutes == 300);
        Assert.Equal(2, earnings.Weeks.Count);
        Assert.All(earnings.Weeks, x => Assert.False(x.IsProjection));
    }

    [Fact]
    public async Task LastPay_IsTheNewestExportedBatchWithTheClinicianInIt()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();

        s.Harness.SignInAs(s.ClinicianUser);
        Assert.Null((await s.Harness.Get<IEarningsService>().Get()).LastPay);

        s.Harness.SignInAs(s.Payroll);
        var batches = s.Harness.Get<IPayrollBatchService>();
        var draft = await batches.CreateDraft(new CreatePayrollBatchModel { PeriodStart = Scenario.Monday, PeriodEnd = Scenario.Monday.PlusDays(6), PayDate = new LocalDate(2026, 10, 16) });
        s.Context.ChangeTracker.Clear();

        s.Harness.SignInAs(s.ClinicianUser);
        Assert.Null((await s.Harness.Get<IEarningsService>().Get()).LastPay); // a draft was not sent to payroll

        s.Harness.SignInAs(s.Payroll);
        await batches.Export(draft.PayrollBatchId, PayrollExportLayouts.Generic);

        s.Harness.SignInAs(s.ClinicianUser);
        var last = (await s.Harness.Get<IEarningsService>().Get()).LastPay!;
        Assert.Equal(new LocalDate(2026, 10, 16), last.PayDate);
        Assert.Equal(2000m, last.Gross);
        Assert.Equal(0m, last.Reimbursements);
    }

    [Fact]
    public async Task OnlyTheClinicianSeesTheirOwn_AndStaffAndApproversAreRefused()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        var earnings = s.Harness.Get<IEarningsService>();

        foreach (var user in new[] { s.Admin, s.Payroll, s.Approver })
        {
            s.Harness.SignInAs(user);
            await Assert.ThrowsAsync<ForbiddenException>(() => earnings.Get());
        }
    }

    [Theory]
    [InlineData(PayFrequencyConstants.Weekly, 2026, 10, 2, 2026, 10, 16)]   // anchor Friday Oct 2, today Wed Oct 14
    [InlineData(PayFrequencyConstants.Weekly, 2026, 10, 16, 2026, 10, 16)]  // anchor in the future
    [InlineData(PayFrequencyConstants.Weekly, 2026, 10, 14, 2026, 10, 14)]  // today is a pay day
    [InlineData(PayFrequencyConstants.BiWeekly, 2026, 10, 2, 2026, 10, 16)]
    [InlineData(PayFrequencyConstants.BiWeekly, 2026, 10, 9, 2026, 10, 23)]
    [InlineData(PayFrequencyConstants.BiWeekly, 2026, 12, 25, 2026, 10, 16)] // anchor months ahead
    public void NextPayDate_CountsFromTheAnchor(PayFrequencyConstants frequency, int ay, int am, int ad, int ey, int em, int ed)
        => Assert.Equal(new DateOnly(ey, em, ed), PaySchedule.Next(frequency, new DateOnly(ay, am, ad), new DateOnly(2026, 10, 14)));

    [Fact]
    public void NextPayDate_TwiceAMonth_IsTheFifteenthOrTheLastDay_AndNothingWithoutASchedule()
    {
        Assert.Equal(new DateOnly(2026, 10, 15), PaySchedule.Next(PayFrequencyConstants.SemiMonthly, null, new DateOnly(2026, 10, 14)));
        Assert.Equal(new DateOnly(2026, 10, 15), PaySchedule.Next(PayFrequencyConstants.SemiMonthly, null, new DateOnly(2026, 10, 15)));
        Assert.Equal(new DateOnly(2026, 10, 31), PaySchedule.Next(PayFrequencyConstants.SemiMonthly, null, new DateOnly(2026, 10, 16)));
        Assert.Equal(new DateOnly(2028, 2, 29), PaySchedule.Next(PayFrequencyConstants.SemiMonthly, null, new DateOnly(2028, 2, 20)));
        Assert.Null(PaySchedule.Next(PayFrequencyConstants.Unknown, new DateOnly(2026, 10, 2), new DateOnly(2026, 10, 14)));
        Assert.Null(PaySchedule.Next(PayFrequencyConstants.Weekly, null, new DateOnly(2026, 10, 14)));
    }

    [Fact]
    public async Task ThePaySchedule_IsSavedWithPayrollSettings_AndShownToTheClinician()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Payroll);
        var settings = s.Harness.Get<IPayrollExportSettingService>();

        Assert.Equal(PayFrequencyConstants.Unknown, (await settings.Get()).PayFrequency);
        Assert.Throws<RequestValidationException>(() => new SavePayrollExportSettingModel { PayFrequency = PayFrequencyConstants.Weekly }.Validate());

        var saved = await settings.Save(new SavePayrollExportSettingModel { PayFrequency = PayFrequencyConstants.BiWeekly, PayAnchorDate = new LocalDate(2026, 10, 9) });
        Assert.Equal(new LocalDate(2026, 10, 23), saved.NextPayDate);

        s.Harness.SignInAs(s.ClinicianUser);
        var earnings = await s.Harness.Get<IEarningsService>().Get();
        Assert.Equal(new LocalDate(2026, 10, 23), earnings.NextPayDate);
        Assert.Equal(PayFrequencyConstants.BiWeekly, earnings.PayFrequency);
    }
}
