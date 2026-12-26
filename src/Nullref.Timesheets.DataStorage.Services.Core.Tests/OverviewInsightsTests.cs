using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Assignment.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Assignment.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Report.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Report.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Report.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>
/// Step 43: the overview cards beyond the first summary. "Today" is Wednesday 2026-10-14; Scenario.Monday (10-05) is one week back and a 40-hour week
/// is billed at 65 (2600) and paid at 50 (2000).
/// </summary>
public class OverviewInsightsTests
{
    private static readonly DateOnly Today = new(2026, 10, 14);

    private static async Task<ReportSummaryModel> Summary(Scenario s, AppUser caller, int weeks = 4)
    {
        s.Harness.SignInAs(caller);
        return await s.Harness.Get<IReportService>().GetSummary(new ReportSummaryFilterModel { Weeks = weeks });
    }

    private static CreateInvoiceDraftModel Period(Scenario s, LocalDate start)
        => new() { FacilityId = s.Facility.Id, PeriodStart = start, PeriodEnd = start.PlusDays(6) };

    private static async Task<InvoiceModel> Invoiced(Scenario s, LocalDate week)
    {
        await s.ApprovedWeek(weekStart: week);
        s.Harness.SignInAs(s.Billing);
        var invoices = s.Harness.Get<IInvoiceService>();
        return await invoices.Issue((await invoices.CreateDraft(Period(s, week))).InvoiceId, new IssueInvoiceModel());
    }

    private static async Task<AppUser> AccountManager(Scenario s, string name = "Morgan Manager", UserRoleConstants role = UserRoleConstants.AccountManager)
    {
        var user = new AppUser { Email = $"{Guid.NewGuid():N}@example.com", DisplayName = name, Role = role, IsActive = true, PasswordHash = "unused" };
        s.Context.AppUser.Add(user);
        await s.Context.SaveChangesAsync();
        return user;
    }

    // ---- the arithmetic ----

    [Fact]
    public void Percentile_InterpolatesBetweenNeighbours()
    {
        Assert.Equal(3.6m, ReportMath.Percentile([1m, 2m, 4m], 0.9m));
        Assert.Equal(2m, ReportMath.Percentile([1m, 2m, 4m], 0.5m));
        Assert.Equal(2.5m, ReportMath.Median([5m, 1m, 3m, 2m]));
        Assert.Null(ReportMath.Median([]));
    }

    [Fact]
    public void Outstanding_IsNothingBeforeIssueOrAfterVoid_AndFallsWithPayments()
    {
        var invoice = new ReceivableInvoice(Guid.NewGuid(), new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 4), null, 1000m, [(new DateOnly(2026, 10, 2), 400m)]);

        Assert.Equal(0m, ReportMath.OutstandingAt(invoice, new DateOnly(2026, 9, 30)));
        Assert.Equal(1000m, ReportMath.OutstandingAt(invoice, new DateOnly(2026, 10, 1)));
        Assert.Equal(600m, ReportMath.OutstandingAt(invoice, new DateOnly(2026, 10, 3)));
        Assert.Equal(0m, ReportMath.OutstandingAt(invoice, new DateOnly(2026, 10, 4)));
    }

    [Fact]
    public void Dso_IsOwedOverInvoicedInTheWindowTimesNinety_AndNullWithNoSales()
    {
        var facility = Guid.NewGuid();
        var other = Guid.NewGuid();
        var invoices = new[]
        {
            new ReceivableInvoice(facility, new DateOnly(2026, 10, 1), null, null, 1000m, [(new DateOnly(2026, 10, 10), 400m)]),
            new ReceivableInvoice(other, new DateOnly(2026, 9, 1), null, null, 500m, []),
            new ReceivableInvoice(facility, new DateOnly(2026, 10, 2), new DateOnly(2026, 10, 3), null, 9999m, []), // voided: not a sale
        };

        // Owed on 10-14: 600 + 500; invoiced in the 90 days to then: 1000 + 500.
        Assert.Equal(66m, ReportMath.Dso(invoices, Today)!.Value, 1);
        Assert.Equal(54m, ReportMath.Dso(invoices, Today, facility)!.Value);
        Assert.Null(ReportMath.Dso(invoices, new DateOnly(2026, 1, 1)));
    }

    [Fact]
    public void UsualDaysLate_AveragesPaidInFullInvoices_AndIgnoresPartPayments()
    {
        var facility = Guid.NewGuid();
        ReceivableInvoice Paid(DateOnly due, DateOnly paid, decimal amount = 100m) => new(facility, due.AddDays(-30), null, due, 100m, [(paid, amount)]);

        var invoices = new[]
        {
            Paid(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 4)), // 3 late
            Paid(new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 17)), // 7 late
            Paid(new DateOnly(2026, 10, 20), new DateOnly(2026, 10, 18)), // early counts as 0
            Paid(new DateOnly(2026, 10, 1), new DateOnly(2026, 12, 1), amount: 50m), // part paid: no history yet
        };

        Assert.Equal(3, ReportMath.UsualDaysLate(invoices, facility));
        Assert.Equal(0, ReportMath.UsualDaysLate(invoices, Guid.NewGuid()));
    }

    [Fact]
    public void Buckets_SplitTheNextNinetyDaysAndTheLastNinety()
    {
        Assert.Equal(0, ReportMath.FutureBucket(Today.AddDays(-5), Today));
        Assert.Equal(0, ReportMath.FutureBucket(Today.AddDays(30), Today));
        Assert.Equal(1, ReportMath.FutureBucket(Today.AddDays(31), Today));
        Assert.Equal(2, ReportMath.FutureBucket(Today.AddDays(90), Today));
        Assert.Null(ReportMath.FutureBucket(Today.AddDays(91), Today));

        Assert.Equal(2, ReportMath.PastBucket(Today, Today));
        Assert.Equal(2, ReportMath.PastBucket(Today.AddDays(-29), Today));
        Assert.Equal(1, ReportMath.PastBucket(Today.AddDays(-30), Today));
        Assert.Equal(0, ReportMath.PastBucket(Today.AddDays(-89), Today));
        Assert.Null(ReportMath.PastBucket(Today.AddDays(-90), Today));
        Assert.Null(ReportMath.PastBucket(Today.AddDays(1), Today));
    }

    // ---- margin ----

    [Fact]
    public async Task Margin_IsBilledLessPay_ByFacilityClinicianAndAccountManager()
    {
        using var s = await Scenario.Create();
        var manager = await AccountManager(s);
        s.Assignment.AccountManagerUserId = manager.Id;
        await s.Context.SaveChangesAsync();
        await s.ApprovedWeek();

        var margin = (await Summary(s, s.Admin)).Margin!;

        var facility = Assert.Single(margin.ByFacility);
        Assert.Equal("Lakeside", facility.Name);
        Assert.Equal(2600m, facility.BilledAmount);
        Assert.Equal(2000m, facility.PayAmount);
        Assert.Equal(600m, facility.MarginAmount);
        Assert.Equal(23.1m, facility.MarginPercent);
        Assert.Equal([0m, 0m, 600m, 0m], facility.WeeklyMargin);
        Assert.Equal("Casey Nurse", Assert.Single(margin.ByClinician).Name);
        var byManager = Assert.Single(margin.ByAccountManager);
        Assert.Equal(manager.Id, byManager.Id);
        Assert.Equal("Morgan Manager", byManager.Name);
        Assert.Equal(600m, byManager.MarginAmount);
    }

    [Fact]
    public async Task Margin_PutsWorkWithNoAccountManagerUnderUnassigned_AndSortsByMarginAmount()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        await s.ApprovedWeek(weekStart: Scenario.Monday.PlusDays(-7));

        var margin = (await Summary(s, s.Admin)).Margin!;

        Assert.Null(margin.ByAccountManager.Single().Id);
        Assert.Equal("Unassigned", margin.ByAccountManager.Single().Name);
        Assert.Equal(1200m, margin.ByFacility.Single().MarginAmount);
    }

    [Fact]
    public async Task Payroll_CannotSeeAnyBillSideCard_ButSeesTheRest()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();

        var report = await Summary(s, s.Payroll);

        Assert.Null(report.Margin);
        Assert.Null(report.CashForecast);
        Assert.Null(report.Dso);
        Assert.Null(report.RevenueAtRisk);
        Assert.All(report.Facilities, x => Assert.Null(x.DsoDays));
        Assert.NotNull(report.CycleTime);
        Assert.NotNull(report.CredentialsExpiring);
        Assert.All(report.OvertimeExposure.ByFacility, x => Assert.Empty(x.Leaks));
    }

    // ---- cash forecast, DSO and revenue at risk ----

    [Fact]
    public async Task CashForecast_PlacesOpenInvoicesApprovedAndWeightedSubmittedTimeInTheirBuckets()
    {
        using var s = await Scenario.Create();
        var invoice = await Invoiced(s, Scenario.Monday.PlusDays(-14)); // 2600
        var entity = await s.Context.Invoice.SingleAsync(x => x.Id == invoice.InvoiceId);
        entity.DueDate = new DateOnly(2026, 10, 30); // 16 days out
        await s.Context.SaveChangesAsync();
        await s.Harness.Get<IInvoiceService>().RecordPayment(invoice.InvoiceId, InvoiceTests.Payment(1000m));
        await s.ApprovedWeek(weekStart: Scenario.Monday.PlusDays(-7)); // approved, not invoiced: 2600

        var submitted = await s.FilledTimesheet(); // 40 h at 65 = 2600 estimated
        await s.Submit(submitted.TimesheetId);
        var rejected = await s.FilledTimesheet(weekStart: Scenario.Monday.PlusDays(-21));
        await s.Submit(rejected.TimesheetId);
        s.Harness.SignInAs(s.Approver);
        await s.Harness.Get<IApprovalService>().Reject(rejected.TimesheetId, new RejectModel { Reason = "Wrong dates" });

        var cash = (await Summary(s, s.Admin)).CashForecast!;

        Assert.Equal(6, cash.Buckets.Count);
        Assert.Equal(0.6667m, cash.ApprovalRate); // two approvals, one rejection
        Assert.Equal([-89, -59, -29, 1, 31, 61], cash.Buckets.Select(x => x.StartDay));
        Assert.Equal([0m, 0m, 1000m, 0m, 0m, 0m], cash.Buckets.Select(x => x.Collected));
        Assert.Equal([0m, 0m, 0m, 1600m, 0m, 0m], cash.Buckets.Select(x => x.OpenInvoices)); // 2600 less the 1000 paid, due in 16 days
        Assert.Equal([0m, 0m, 0m, 0m, 2600m, 0m], cash.Buckets.Select(x => x.ApprovedNotInvoiced)); // next run in 7 days plus 30 days' terms
        Assert.Equal([0m, 0m, 0m, 0m, 1733.33m, 0m], cash.Buckets.Select(x => x.SubmittedWeighted)); // 2600 x 2/3, 14 days to approve plus terms
    }

    [Fact]
    public async Task AFacilityThatPaysLate_PushesItsOpenInvoicesBack()
    {
        using var s = await Scenario.Create();
        var paid = await Invoiced(s, Scenario.Monday.PlusDays(-21));
        var entity = await s.Context.Invoice.SingleAsync(x => x.Id == paid.InvoiceId);
        entity.DueDate = new DateOnly(2026, 10, 4);
        await s.Context.SaveChangesAsync();
        await s.Harness.Get<IInvoiceService>().RecordPayment(paid.InvoiceId, InvoiceTests.Payment(paid.Total, date: new LocalDate(2026, 10, 14))); // ten days late

        var open = await Invoiced(s, Scenario.Monday.PlusDays(-14));
        var openEntity = await s.Context.Invoice.SingleAsync(x => x.Id == open.InvoiceId);
        openEntity.DueDate = new DateOnly(2026, 11, 3); // 20 days out, 30 once the usual lateness is added
        await s.Context.SaveChangesAsync();

        var cash = (await Summary(s, s.Admin)).CashForecast!;

        Assert.Equal(2600m, cash.Buckets[3].OpenInvoices);
        Assert.Equal(0m, cash.Buckets[4].OpenInvoices);

        openEntity.DueDate = new DateOnly(2026, 11, 5); // 22 days, 32 with the lateness: next bucket
        await s.Context.SaveChangesAsync();
        cash = (await Summary(s, s.Admin)).CashForecast!;
        Assert.Equal(0m, cash.Buckets[3].OpenInvoices);
        Assert.Equal(2600m, cash.Buckets[4].OpenInvoices);
    }

    [Fact]
    public async Task Dso_IsWhatIsOwedOverWhatWasInvoiced_ForTheAgencyAndEachFacility()
    {
        using var s = await Scenario.Create();
        var invoice = await Invoiced(s, Scenario.Monday); // 2600 issued today
        await s.Harness.Get<IInvoiceService>().RecordPayment(invoice.InvoiceId, InvoiceTests.Payment(1000m));

        var report = await Summary(s, s.Admin);

        Assert.Equal(55.4m, report.Dso!.Days); // 1600 / 2600 x 90
        Assert.Null(report.Dso.PreviousDays);
        Assert.Equal(55.4m, report.Facilities.Single(x => x.Name == "Lakeside").DsoDays);
        Assert.Null(report.Facilities.Single(x => x.Name == "Elsewhere").DsoDays);
    }

    [Fact]
    public async Task RevenueAtRisk_ValuesEachStage_AndCountsTheApproversWaitedOn()
    {
        using var s = await Scenario.Create();
        var draft = await s.FilledTimesheet(weekStart: Scenario.Monday.PlusDays(-28)); // draft well past its week end
        var stale = await s.FilledTimesheet();
        await s.Submit(stale.TimesheetId);
        var sheet = await s.Context.Timesheet.SingleAsync(x => x.Id == stale.TimesheetId);
        sheet.SubmittedTimestamp = ServiceHarness.Now.AddDays(-3);
        var rejected = await s.FilledTimesheet(weekStart: Scenario.Monday.PlusDays(-21));
        await s.Submit(rejected.TimesheetId);
        s.Harness.SignInAs(s.Approver);
        await s.Harness.Get<IApprovalService>().Reject(rejected.TimesheetId, new RejectModel { Reason = "Wrong dates" });
        await s.ApprovedWeek(weekStart: Scenario.Monday.PlusDays(-7));
        var overdue = await Invoiced(s, Scenario.Monday.PlusDays(-14));
        var invoice = await s.Context.Invoice.SingleAsync(x => x.Id == overdue.InvoiceId);
        invoice.DueDate = new DateOnly(2026, 10, 10);
        await s.Context.SaveChangesAsync();

        var risk = (await Summary(s, s.Admin)).RevenueAtRisk!;

        Assert.NotEqual(Guid.Empty, draft.TimesheetId);
        var stages = risk.Stages.ToDictionary(x => x.Stage);
        foreach (var stage in new[]
                 {
                     ReportRiskStageConstants.DraftPastWeekEnd, ReportRiskStageConstants.SubmittedOverTwoDays, ReportRiskStageConstants.Rejected,
                     ReportRiskStageConstants.ApprovedNotInvoiced, ReportRiskStageConstants.Overdue,
                 })
        {
            Assert.Equal(1, stages[stage].Count);
            Assert.Equal(2600m, stages[stage].Amount);
        }

        Assert.Equal(2600m, risk.WaitingOnApproversAmount);
        Assert.Equal(1, risk.WaitingOnApproversCount);
    }

    [Fact]
    public async Task RevenueAtRisk_IgnoresRecentSubmissions_AndDraftsOfTheCurrentWeek()
    {
        using var s = await Scenario.Create();
        var recent = await s.FilledTimesheet();
        await s.Submit(recent.TimesheetId); // submitted just now
        await s.FilledTimesheet(weekStart: new LocalDate(2026, 10, 12)); // this week's draft

        var risk = (await Summary(s, s.Admin)).RevenueAtRisk!;

        Assert.All(risk.Stages, x => Assert.Equal(0, x.Count));
        Assert.Equal(0, risk.WaitingOnApproversCount);
    }

    // ---- cycle time ----

    [Fact]
    public async Task CycleTime_GivesMedianAndNinetiethPercentileForEachStep_AndWeeklyTrend()
    {
        using var s = await Scenario.Create();
        var weeks = new[] { (Scenario.Monday.PlusDays(-14), 1), (Scenario.Monday.PlusDays(-7), 2), (Scenario.Monday, 4) };
        foreach (var (week, approvalDays) in weeks)
        {
            var id = await s.ApprovedWeek(weekStart: week);
            var end = await s.Context.ShiftEntry.Where(x => x.TimesheetId == id).MaxAsync(x => x.EndTimestamp);
            var sheet = await s.Context.Timesheet.SingleAsync(x => x.Id == id);
            sheet.SubmittedTimestamp = end.AddDays(2);
            sheet.ApprovedTimestamp = end.AddDays(2 + approvalDays);
        }

        await s.Context.SaveChangesAsync();

        var cycle = (await Summary(s, s.Admin)).CycleTime;

        var toSubmitted = cycle.Steps.Single(x => x.Step == ReportCycleStepConstants.ShiftEndToSubmitted);
        Assert.Equal(3, toSubmitted.Samples);
        Assert.Equal(2m, toSubmitted.MedianDays);
        var toApproved = cycle.Steps.Single(x => x.Step == ReportCycleStepConstants.SubmittedToApproved);
        Assert.Equal(2m, toApproved.MedianDays);
        Assert.Equal(3.6m, toApproved.P90Days);
        var toInvoiced = cycle.Steps.Single(x => x.Step == ReportCycleStepConstants.ApprovedToInvoiced);
        Assert.Equal(0, toInvoiced.Samples);
        Assert.Null(toInvoiced.MedianDays);
        Assert.Equal([3m, 4m, 6m, null], cycle.Weekly.Select(x => x.MedianDays));
        Assert.Equal(new LocalDate(2026, 9, 21), cycle.Weekly[0].WeekStart);
    }

    [Fact]
    public async Task CycleTime_MeasuresInvoicingAndPaymentFromTheInvoiceDates()
    {
        using var s = await Scenario.Create();
        var invoice = await Invoiced(s, Scenario.Monday);
        var entity = await s.Context.Invoice.SingleAsync(x => x.Id == invoice.InvoiceId);
        var sheet = await s.Context.Timesheet.SingleAsync(x => x.InvoiceId == invoice.InvoiceId);
        sheet.ApprovedTimestamp = new DateTime(2026, 10, 6, 12, 0, 0, DateTimeKind.Utc);
        entity.IssuedTimestamp = new DateTime(2026, 10, 9, 12, 0, 0, DateTimeKind.Utc);
        entity.PaidTimestamp = new DateTime(2026, 10, 19, 12, 0, 0, DateTimeKind.Utc);
        await s.Context.SaveChangesAsync();

        var cycle = (await Summary(s, s.Admin)).CycleTime;

        Assert.Equal(3m, cycle.Steps.Single(x => x.Step == ReportCycleStepConstants.ApprovedToInvoiced).MedianDays);
        Assert.Equal(10m, cycle.Steps.Single(x => x.Step == ReportCycleStepConstants.InvoicedToPaid).MedianDays);
    }

    // ---- overtime exposure ----

    [Fact]
    public async Task OvertimeExposure_ShowsThePremiumShare_ByFacilityAndClinician()
    {
        using var s = await Scenario.Create(OvertimeRuleConstants.Weekly40);
        await s.ApprovedWeek(days: 5, hours: 9); // 40 regular, 5 overtime

        var exposure = (await Summary(s, s.Admin)).OvertimeExposure;

        var facility = Assert.Single(exposure.ByFacility);
        Assert.Equal("Lakeside", facility.Name);
        Assert.Equal(2700, facility.TotalMinutes);
        Assert.Equal(300, facility.OvertimeMinutes);
        Assert.Equal(0, facility.DoubleTimeMinutes);
        Assert.Empty(facility.Leaks);
        Assert.Equal("Casey Nurse", Assert.Single(exposure.ByClinician).Name);
    }

    [Fact]
    public async Task OvertimeExposure_FlagsARateCardThatBillsOvertimeBelowItsPayMultiplier_OrNotAtAll()
    {
        using var s = await Scenario.Create(OvertimeRuleConstants.Weekly40);
        var overtime = await s.Context.RateLine.SingleAsync(x => x.RateType == RateTypeConstants.Overtime);

        Assert.Empty((await Summary(s, s.Admin)).OvertimeExposure.ByFacility); // 1.5 x bill against 1.5 x pay

        overtime.BillRate = 90m; // 1.38 x the regular bill rate against 1.5 x on pay
        await s.Context.SaveChangesAsync();
        var below = Assert.Single((await Summary(s, s.Admin)).OvertimeExposure.ByFacility);
        Assert.Equal([ReportOvertimeLeakConstants.BillMultiplierBelowPay], below.Leaks);

        overtime.BillRate = 0m;
        await s.Context.SaveChangesAsync();
        var none = Assert.Single((await Summary(s, s.Admin)).OvertimeExposure.ByFacility);
        Assert.Equal([ReportOvertimeLeakConstants.NoBillRate], none.Leaks);
    }

    [Fact]
    public async Task OvertimeExposure_IgnoresAssignmentsThatCannotPayOvertime()
    {
        using var s = await Scenario.Create(OvertimeRuleConstants.None);
        (await s.Context.RateLine.SingleAsync(x => x.RateType == RateTypeConstants.Overtime)).BillRate = 0m;
        await s.Context.SaveChangesAsync();

        Assert.Empty((await Summary(s, s.Admin)).OvertimeExposure.ByFacility);
    }

    // ---- runway ----

    [Fact]
    public async Task Runway_ListsAssignmentsEndingSoon_WithRunRateAndRevenueAtStake()
    {
        using var s = await Scenario.Create();
        s.Assignment.EndDate = new DateOnly(2026, 11, 4); // 21 days out
        s.Assignment.ExternalSource = "Hirehub";
        s.Assignment.ExternalReference = "HH-1";
        await s.Context.SaveChangesAsync();
        await s.ApprovedWeek();
        await s.ApprovedWeek(weekStart: Scenario.Monday.PlusDays(-7));

        var item = Assert.Single((await Summary(s, s.Admin)).Runway);

        Assert.Equal(s.Assignment.Id, item.AssignmentId);
        Assert.Equal("Casey Nurse", item.ClinicianName);
        Assert.Equal(new LocalDate(2026, 11, 4), item.EndDate);
        Assert.Equal(21, item.DaysLeft);
        Assert.Equal(2600m, item.WeeklyBilled);
        Assert.Equal(7800m, item.RevenueAtStake); // three more weeks
        Assert.Equal("Hirehub", item.ExternalSource);
        Assert.Equal("HH-1", item.ExternalReference);
    }

    [Fact]
    public async Task Runway_LeavesOutLongAssignments_AndHidesMoneyFromPayroll()
    {
        using var s = await Scenario.Create();
        Assert.Empty((await Summary(s, s.Admin)).Runway); // ends 2026-12-31

        s.Assignment.EndDate = new DateOnly(2026, 10, 20);
        await s.Context.SaveChangesAsync();
        await s.ApprovedWeek();

        var item = Assert.Single((await Summary(s, s.Payroll)).Runway);
        Assert.Null(item.WeeklyBilled);
        Assert.Null(item.RevenueAtStake);
    }

    // ---- credentials and flags ----

    [Fact]
    public async Task CredentialsExpiring_CountsExpiredAndSoon_SoonestFirst()
    {
        using var s = await Scenario.Create();
        var type = new CredentialType { Name = "RN license" };
        s.Context.CredentialType.Add(type);
        s.Context.ClinicianCredential.AddRange(
            new ClinicianCredential { ClinicianId = s.Clinician.Id, CredentialTypeId = type.Id, ExpiresDate = new DateOnly(2026, 10, 24) },
            new ClinicianCredential { ClinicianId = s.Clinician.Id, CredentialTypeId = type.Id, ExpiresDate = new DateOnly(2026, 10, 1) },
            new ClinicianCredential { ClinicianId = s.Clinician.Id, CredentialTypeId = type.Id, ExpiresDate = new DateOnly(2027, 3, 1) },
            new ClinicianCredential { ClinicianId = s.Clinician.Id, CredentialTypeId = type.Id });
        await s.Context.SaveChangesAsync();

        var credentials = (await Summary(s, s.Admin)).CredentialsExpiring!;

        Assert.Equal(2, credentials.Count);
        Assert.Equal(1, credentials.ExpiredCount);
        Assert.Equal([-13, 10], credentials.Items.Select(x => x.DaysLeft));
        Assert.Equal("Casey Nurse", credentials.Items[0].ClinicianName);
        Assert.Equal("RN license", credentials.Items[0].CredentialType);
    }

    [Fact]
    public async Task Flags_CountOpenOnesByKind_MostSeriousFirst_LeavingOutAcknowledgedAndInvoiced()
    {
        using var s = await Scenario.Create();
        var open = (await s.FilledTimesheet()).TimesheetId;
        var invoiced = await s.ApprovedWeek(weekStart: Scenario.Monday.PlusDays(-7));
        s.Context.TimesheetFlag.AddRange(
            new TimesheetFlag { TimesheetId = open, Kind = TimesheetFlagKindConstants.LongShift, Severity = FlagSeverityConstants.Alert, Fingerprint = "a", Message = "a" },
            new TimesheetFlag { TimesheetId = open, Kind = TimesheetFlagKindConstants.LongShift, Severity = FlagSeverityConstants.Alert, Fingerprint = "b", Message = "b" },
            new TimesheetFlag { TimesheetId = open, Kind = TimesheetFlagKindConstants.NoBreak, Severity = FlagSeverityConstants.Warning, Fingerprint = "c", Message = "c" },
            new TimesheetFlag { TimesheetId = open, Kind = TimesheetFlagKindConstants.ShortRest, Severity = FlagSeverityConstants.Warning, Fingerprint = "d", Message = "d", AcknowledgedTimestamp = ServiceHarness.Now },
            new TimesheetFlag { TimesheetId = invoiced, Kind = TimesheetFlagKindConstants.OverTemplate, Severity = FlagSeverityConstants.Info, Fingerprint = "e", Message = "e" });
        s.Context.Timesheet.Single(x => x.Id == invoiced).Status = TimesheetStatusConstants.Invoiced;
        await s.Context.SaveChangesAsync();

        var flags = (await Summary(s, s.Admin)).Flags;

        Assert.Equal(2, flags.Count);
        Assert.Equal(TimesheetFlagKindConstants.LongShift, flags[0].Kind);
        Assert.Equal(2, flags[0].Count);
        Assert.Equal(FlagSeverityConstants.Alert, flags[0].Severity);
        Assert.Equal(TimesheetFlagKindConstants.NoBreak, flags[1].Kind);
    }

    // ---- account managers ----

    private static SaveAssignmentModel Save(Scenario s, Guid? manager) => new()
    {
        ClinicianId = s.Clinician.Id,
        FacilityId = s.Facility.Id,
        StartDate = new LocalDate(2026, 9, 1),
        EndDate = new LocalDate(2026, 12, 31),
        OvertimeRule = OvertimeRuleConstants.None,
        Status = AssignmentStatusConstants.Active,
        Title = "Locum RN",
        AccountManagerUserId = manager,
    };

    [Fact]
    public async Task AnAssignment_CanBeGivenAnAccountManager_AndTheNameComesBack()
    {
        using var s = await Scenario.Create();
        var manager = await AccountManager(s);
        s.Harness.SignInAs(s.Admin);
        var assignments = s.Harness.Get<IAssignmentService>();

        var saved = await assignments.Update(s.Assignment.Id, Save(s, manager.Id));

        Assert.Equal(manager.Id, saved.AccountManagerUserId);
        Assert.Equal("Morgan Manager", saved.AccountManagerName);
        Assert.Equal("Morgan Manager", (await assignments.List(new AssignmentFilterModel())).Items.Single().AccountManagerName);

        var cleared = await assignments.Update(s.Assignment.Id, Save(s, null));
        Assert.Null(cleared.AccountManagerUserId);
        Assert.Null(cleared.AccountManagerName);
    }

    [Fact]
    public async Task AnAccountManager_MustBeAnActiveAccountManagerOrAdmin()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Admin);
        var assignments = s.Harness.Get<IAssignmentService>();
        var inactive = await AccountManager(s, "Gone Manager");
        inactive.IsActive = false;
        await s.Context.SaveChangesAsync();

        await Assert.ThrowsAsync<RequestValidationException>(() => assignments.Update(s.Assignment.Id, Save(s, s.Billing.Id)));
        await Assert.ThrowsAsync<RequestValidationException>(() => assignments.Update(s.Assignment.Id, Save(s, inactive.Id)));
        await Assert.ThrowsAsync<RequestValidationException>(() => assignments.Update(s.Assignment.Id, Save(s, Guid.NewGuid())));
        Assert.NotNull((await assignments.Update(s.Assignment.Id, Save(s, s.Admin.Id))).AccountManagerUserId);
    }

    [Fact]
    public async Task AccountManagers_ListsActiveAccountManagersAndAdmins()
    {
        using var s = await Scenario.Create();
        var manager = await AccountManager(s, "Zed Manager");
        var gone = await AccountManager(s, "Gone Manager");
        gone.IsActive = false;
        await s.Context.SaveChangesAsync();
        s.Harness.SignInAs(s.Billing);

        var list = await s.Harness.Get<IAssignmentService>().AccountManagers();

        Assert.Equal(["Admin", "Zed Manager"], list.Select(x => x.Name));
        Assert.Contains(list, x => x.UserId == manager.Id);
    }

    [Fact]
    public async Task TheBoard_CanBeNarrowedToOneAccountManager()
    {
        using var s = await Scenario.Create();
        var manager = await AccountManager(s);
        s.Assignment.AccountManagerUserId = manager.Id;
        await s.Context.SaveChangesAsync();
        await s.FilledTimesheet();
        s.Harness.SignInAs(s.Admin);
        var timesheets = s.Harness.Get<ITimesheetService>();

        var mine = await timesheets.Board(new TimesheetBoardQueryModel { AccountManagerUserId = manager.Id });
        var other = await timesheets.Board(new TimesheetBoardQueryModel { AccountManagerUserId = Guid.NewGuid() });

        Assert.Equal(1, mine.Columns.Sum(x => x.Count));
        Assert.Equal(0, other.Columns.Sum(x => x.Count));
    }
}
