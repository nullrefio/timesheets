using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Report.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Report.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>"Today" is Wednesday 2026-10-14, so the current week starts Monday 2026-10-12 and Scenario.Monday (10-05) is one week back.</summary>
public class ReportTests
{
    private static readonly LocalDate CurrentMonday = new(2026, 10, 12);

    private static async Task<ReportSummaryModel> Summary(Scenario s, AppUser caller, int weeks = 4)
    {
        s.Harness.SignInAs(caller);
        return await s.Harness.Get<IReportService>().GetSummary(new ReportSummaryFilterModel { Weeks = weeks });
    }

    [Fact]
    public async Task Weeks_AreOldestFirst_EndWithTheCurrentWeek_AndIncludeEmptyOnes()
    {
        using var s = await Scenario.Create();

        var report = await Summary(s, s.Admin, weeks: 4);

        Assert.Equal(4, report.Weeks.Count);
        Assert.Equal(new LocalDate(2026, 9, 21), report.PeriodStart);
        Assert.Equal(CurrentMonday.PlusDays(6), report.PeriodEnd);
        Assert.Equal(CurrentMonday, report.Weeks[^1].WeekStart);
        Assert.All(report.Weeks, w => Assert.Equal(0, w.TimesheetCount));
    }

    [Fact]
    public async Task ApprovedWeek_LandsInItsWeek_WithHoursAndAmountsFromTheCalculatedLines()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek(); // 40 h regular: bill 65, pay 50

        var report = await Summary(s, s.Admin);

        var week = report.Weeks.Single(w => w.WeekStart == Scenario.Monday);
        Assert.Equal(2400, week.RegularMinutes);
        Assert.Equal(2600m, week.BilledAmount);
        Assert.Equal(2000m, week.PayAmount);
        Assert.Equal(1, week.TimesheetCount);
        Assert.Equal(0m, report.Weeks.Where(w => w.WeekStart != Scenario.Monday).Sum(w => w.BilledAmount!.Value));
        Assert.Equal(2000m, report.PayByWorkerType!.W2Amount);
        Assert.Equal(0m, report.PayByWorkerType.Contractor1099Amount);
    }

    [Fact]
    public async Task Overtime_IsSplitFromRegularMinutes()
    {
        using var s = await Scenario.Create(OvertimeRuleConstants.Weekly40);
        await s.ApprovedWeek(days: 5, hours: 9); // 45 h: 40 regular, 5 overtime

        var week = (await Summary(s, s.Admin)).Weeks.Single(w => w.WeekStart == Scenario.Monday);

        Assert.Equal(2400, week.RegularMinutes);
        Assert.Equal(300, week.OvertimeMinutes);
        Assert.Equal(2600m + 5 * 97.5m, week.BilledAmount);
    }

    [Fact]
    public async Task A1099Clinician_IsSplitOutOfW2Pay()
    {
        using var s = await Scenario.Create();
        s.Clinician.WorkerType = WorkerTypeConstants.Contractor1099;
        await s.Context.SaveChangesAsync();
        await s.ApprovedWeek();

        var split = (await Summary(s, s.Admin)).PayByWorkerType!;

        Assert.Equal(0m, split.W2Amount);
        Assert.Equal(2000m, split.Contractor1099Amount);
    }

    [Fact]
    public async Task StatusTotals_CountEveryStatus_AndOnlyApprovedAndInvoicedCarryMoney()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek(weekStart: Scenario.Monday.PlusDays(-7));
        var submitted = await s.FilledTimesheet(weekStart: Scenario.Monday);
        await s.Submit(submitted.TimesheetId);
        await s.FilledTimesheet(weekStart: CurrentMonday); // stays a draft

        var totals = (await Summary(s, s.Admin)).StatusTotals.ToDictionary(x => x.Status);

        Assert.Equal(5, totals.Count);
        Assert.Equal(1, totals[TimesheetStatusConstants.Draft].Count);
        Assert.Equal(1, totals[TimesheetStatusConstants.Submitted].Count);
        Assert.Equal(1, totals[TimesheetStatusConstants.Approved].Count);
        Assert.Equal(0, totals[TimesheetStatusConstants.Invoiced].Count);
        Assert.Equal(2600m, totals[TimesheetStatusConstants.Approved].BilledAmount);
        Assert.Equal(0m, totals[TimesheetStatusConstants.Submitted].BilledAmount);
    }

    [Fact]
    public async Task WeeksOutsideTheWindow_AreLeftOut()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek(weekStart: new LocalDate(2026, 9, 7)); // five weeks before the current one

        var narrow = await Summary(s, s.Admin, weeks: 4);
        var wide = await Summary(s, s.Admin, weeks: 8);

        Assert.Equal(0, narrow.StatusTotals.Sum(x => x.Count));
        Assert.Equal(1, wide.StatusTotals.Sum(x => x.Count));
    }

    [Fact]
    public async Task ASundayStartWeek_IsFiledWithTheMondayWeekItMostlyOverlaps()
    {
        using var s = await Scenario.Create();
        var sunday = new DateOnly(2026, 10, 4); // Sunday 10-04 to Saturday 10-10
        s.Context.Timesheet.Add(new Timesheet { AssignmentId = s.Assignment.Id, WeekStart = sunday });
        await s.Context.SaveChangesAsync();

        var weeks = (await Summary(s, s.Admin)).Weeks;

        Assert.Equal(1, weeks.Single(w => w.WeekStart == Scenario.Monday).TimesheetCount);
        Assert.Equal(0, weeks.Single(w => w.WeekStart == Scenario.Monday.PlusDays(-7)).TimesheetCount);
    }

    [Fact]
    public async Task Facilities_ListEveryActiveFacility_WithTheirOwnNumbers_BusiestFirst()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        var submitted = await s.FilledTimesheet(weekStart: CurrentMonday);
        await s.Submit(submitted.TimesheetId);

        var facilities = (await Summary(s, s.Admin)).Facilities;

        Assert.Equal(["Lakeside", "Elsewhere"], facilities.Select(x => x.Name));
        var lakeside = facilities[0];
        Assert.Equal(1, lakeside.ActiveClinicians);
        Assert.Equal(2400, lakeside.Minutes);
        Assert.Equal(2600m, lakeside.BilledAmount);
        Assert.Equal(2000m, lakeside.PayAmount);
        Assert.Equal(1, lakeside.SubmittedCount);
        Assert.Equal([0m, 0m, 2600m, 0m], lakeside.WeeklyBilled);
        var other = facilities[1];
        Assert.Equal(0, other.ActiveClinicians);
        Assert.Equal(0m, other.BilledAmount);
        Assert.Equal([0m, 0m, 0m, 0m], other.WeeklyBilled);
    }

    [Fact]
    public async Task Receivables_AreBucketedByDueDate_AndSplitFromCollected()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        await s.ApprovedWeek(weekStart: Scenario.Monday.PlusDays(-7));
        s.Harness.SignInAs(s.Billing);
        var invoices = s.Harness.Get<IInvoiceService>();
        var first = await invoices.Issue((await invoices.CreateDraft(Period(s, Scenario.Monday))).InvoiceId, new IssueInvoiceModel()); // due 2026-11-13: 30 days out
        var second = await invoices.Issue((await invoices.CreateDraft(Period(s, Scenario.Monday.PlusDays(-7)))).InvoiceId, new IssueInvoiceModel());
        var overdue = await s.Context.Invoice.SingleAsync(x => x.Id == second.InvoiceId);
        overdue.DueDate = new DateOnly(2026, 10, 10);
        await s.Context.SaveChangesAsync();

        var before = (await Summary(s, s.Admin)).Receivables!;

        Assert.Equal(2600m, before.DueIn8To30.Amount);
        Assert.Equal(1, before.DueIn8To30.Count);
        Assert.Equal(2600m, before.Overdue.Amount);
        Assert.Equal(1, before.Overdue.Count);
        Assert.Equal(0m, before.CollectedAmount);

        s.Harness.SignInAs(s.Billing);
        await invoices.RecordPayment(first.InvoiceId, new SaveInvoicePaymentModel { Amount = first.Total, ReceivedDate = new NodaTime.LocalDate(2026, 10, 14), Method = InvoicePaymentMethodConstants.Check });
        var after = await Summary(s, s.Admin);

        Assert.Equal(0, after.Receivables!.DueIn8To30.Count);
        Assert.Equal(2600m, after.Receivables.CollectedAmount);
        Assert.Equal(2600m, after.Facilities.Single(x => x.Name == "Lakeside").ReceivableAmount);
    }

    [Fact]
    public async Task Attention_ListsRejectedStaleDraftInvoicesAndPendingCorrections()
    {
        using var s = await Scenario.Create();
        var rejected = await s.FilledTimesheet(weekStart: Scenario.Monday.PlusDays(-14));
        await s.Submit(rejected.TimesheetId);
        s.Harness.SignInAs(s.Approver);
        await s.Harness.Get<IApprovalService>().Reject(rejected.TimesheetId, new RejectModel { Reason = "Wrong dates" });

        var stale = await s.FilledTimesheet(weekStart: Scenario.Monday.PlusDays(-7));
        await s.Submit(stale.TimesheetId);
        var sheet = await s.Context.Timesheet.SingleAsync(x => x.Id == stale.TimesheetId);
        sheet.SubmittedTimestamp = ServiceHarness.Now.AddDays(-8);
        await s.Context.SaveChangesAsync();

        await s.ApprovedWeek();
        s.Harness.SignInAs(s.Billing);
        var draft = await s.Harness.Get<IInvoiceService>().CreateDraft(Period(s, Scenario.Monday));

        var attention = (await Summary(s, s.Admin, weeks: 8)).Attention;

        Assert.Equal(1, attention.Single(x => x.Kind == ReportAttentionKindConstants.RejectedTimesheets).Count);
        Assert.Equal(1, attention.Single(x => x.Kind == ReportAttentionKindConstants.StaleSubmitted).Count);
        var invoice = attention.Single(x => x.Kind == ReportAttentionKindConstants.DraftInvoice);
        Assert.Equal(draft.InvoiceId, invoice.InvoiceId);
        Assert.Equal("Lakeside", invoice.FacilityName);
        Assert.Equal(2600m, invoice.Amount);
        Assert.DoesNotContain(attention, x => x.Kind == ReportAttentionKindConstants.PendingCorrections);
    }

    [Fact]
    public async Task Payroll_SeesPaySide_ButNotBillSide()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();

        var report = await Summary(s, s.Payroll);

        var week = report.Weeks.Single(w => w.WeekStart == Scenario.Monday);
        Assert.Equal(2000m, week.PayAmount);
        Assert.Null(week.BilledAmount);
        Assert.All(report.StatusTotals, x => Assert.Null(x.BilledAmount));
        Assert.All(report.Facilities, x => Assert.Null(x.BilledAmount));
        Assert.All(report.Facilities, x => Assert.Null(x.WeeklyBilled));
        Assert.Null(report.Receivables);
        Assert.NotNull(report.PayByWorkerType);
    }

    [Fact]
    public async Task ApproversAndClinicians_AreRefused()
    {
        using var s = await Scenario.Create();

        await Assert.ThrowsAsync<ForbiddenException>(() => Summary(s, s.Approver));
        await Assert.ThrowsAsync<ForbiddenException>(() => Summary(s, s.ClinicianUser));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(105)]
    public async Task WeeksOutsideTheRange_AreRejected(int weeks)
    {
        using var s = await Scenario.Create();

        await Assert.ThrowsAsync<RequestValidationException>(() => Summary(s, s.Admin, weeks));
    }

    private static CreateInvoiceDraftModel Period(Scenario s, LocalDate start)
        => new() { FacilityId = s.Facility.Id, PeriodStart = start, PeriodEnd = start.PlusDays(6) };
}
