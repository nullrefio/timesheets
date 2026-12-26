using Microsoft.Extensions.DependencyInjection;
using Nullref.Timesheets.DataStorage;
using Nullref.Timesheets.Infrastructure;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Layouts;
using Nullref.Timesheets.DataStorage.Services.Core;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Audit.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Digest.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Earnings.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.FacilityPortal.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.FacilityPortal.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Audit.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Report.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Report.Services;

namespace Nullref.Timesheets.MockData.Tests;

public class MockDataTests : IClassFixture<GeneratedData>
{
    private readonly GeneratedData _data;

    public MockDataTests(GeneratedData data)
    {
        _data = data;
    }

    [Fact]
    public void Shape_MatchesThePlan()
    {
        var s = _data.Summary;

        Assert.Equal(10, s.Facilities);
        Assert.True(s.TimeZones >= 3, $"{s.TimeZones} time zones");
        Assert.Equal(40, s.Assignments);
        Assert.True(s.W2Assignments > 0 && s.Contractor1099Assignments > 0);
        Assert.Equal(2, s.PayrollBatches);
        Assert.True(s.Timesheets > 300, $"{s.Timesheets} timesheets");
    }

    [Fact]
    public async Task IncludesCalifornia_AndAtLeastThreeZones()
    {
        await using var db = _data.NewContext();

        var facilities = await db.Facility.AsNoTracking().ToListAsync();

        Assert.Contains(facilities, f => f.State == "CA" && f.TimeZoneId == "America/Los_Angeles");
        Assert.True(facilities.Select(f => f.TimeZoneId).Distinct().Count() >= 3);
        Assert.True((await db.Assignment.AsNoTracking().Where(a => a.OvertimeRule == OvertimeRuleConstants.CaliforniaDaily).CountAsync()) > 0);
    }

    [Theory]
    [InlineData(TimesheetStatusConstants.Draft)]
    [InlineData(TimesheetStatusConstants.Submitted)]
    [InlineData(TimesheetStatusConstants.Approved)]
    [InlineData(TimesheetStatusConstants.Rejected)]
    [InlineData(TimesheetStatusConstants.Invoiced)]
    public void EveryTimesheetStatus_IsPresent(TimesheetStatusConstants status)
        => Assert.True(_data.Summary.TimesheetsByStatus.GetValueOrDefault(status) > 0, status.ToString());

    [Theory]
    [InlineData(InvoiceStatusConstants.Draft)]
    [InlineData(InvoiceStatusConstants.Issued)]
    [InlineData(InvoiceStatusConstants.Paid)]
    [InlineData(InvoiceStatusConstants.Void)]
    public void EveryInvoiceStatus_IsPresent(InvoiceStatusConstants status)
        => Assert.True(_data.Summary.InvoicesByStatus.GetValueOrDefault(status) > 0, status.ToString());

    [Fact]
    public async Task Accounts_ShowEveryStatus_AndSomeoneHasAResetInTheirInbox()
    {
        await using var db = _data.NewContext();
        var users = await db.AppUser.AsNoTracking().ToListAsync();

        // Invited: no password yet, with an invitation waiting. Locked: refuses sign-in until the lock passes.
        var invited = users.Where(x => x.PasswordHash == string.Empty).ToList();
        Assert.Equal(2, invited.Count);
        foreach (var user in invited)
            Assert.True(await db.NotificationMessage.AnyAsync(x => x.RecipientUserId == user.Id && x.Kind == NotificationKindConstants.AccountInvited));
        Assert.Contains(users, x => x.LockedUntilTimestamp > GeneratedData.Now);

        var billing = users.Single(x => x.Email == "billing@example.test");
        Assert.True(await db.NotificationMessage.AnyAsync(x => x.RecipientUserId == billing.Id && x.Kind == NotificationKindConstants.PasswordReset));
        Assert.Equal(users.Count, users.Select(x => x.SecurityStamp).Distinct().Count());
    }

    [Fact]
    public async Task EveryRoleHasAPopulatedInbox_WithTextsAndEmails_DatedInThePast()
    {
        await using var db = _data.NewContext();
        var messages = await db.NotificationMessage.AsNoTracking().ToListAsync();

        Assert.True(messages.Count > 300, $"{messages.Count} messages");
        Assert.Contains(messages, x => x.Channel == NotificationChannelConstants.Sms);
        Assert.Contains(messages, x => x.Kind == NotificationKindConstants.ApprovalRequested);
        Assert.Contains(messages, x => x.Kind == NotificationKindConstants.TimesheetApproved);
        Assert.Contains(messages, x => x.Kind == NotificationKindConstants.TimesheetRejected);
        Assert.Contains(messages, x => x.Kind == NotificationKindConstants.InvoiceIssued);
        Assert.All(messages, x => Assert.True(x.QueuedTimestamp <= GeneratedData.Now, $"{x.Kind} queued in the future"));
        Assert.Contains(messages, x => x.ReadTimestamp is null);
        Assert.Contains(messages, x => x.ReadTimestamp is not null);
        // Demo accounts are on a suppressed domain: nothing is waiting for a provider.
        Assert.DoesNotContain(messages, x => x.DeliveryStatus == NotificationDeliveryStatusConstants.Pending);

        var userIds = messages.Where(x => x.RecipientUserId != null).Select(x => x.RecipientUserId!.Value).Distinct().ToList();
        foreach (var role in new[] { UserRoleConstants.Approver, UserRoleConstants.Clinician })
            Assert.True(await db.AppUser.AsNoTracking().AnyAsync(x => x.Role == role && userIds.Contains(x.Id)), $"no {role} has a message");
    }

    [Fact]
    public async Task Data_IsRelativeToToday_AndOnlyInThePast()
    {
        await using var db = _data.NewContext();
        var today = DateOnly.FromDateTime(GeneratedData.Now);

        var weeks = await db.Timesheet.AsNoTracking().Select(t => t.WeekStart).ToListAsync();

        Assert.True(weeks.Min() >= today.AddDays(-7 * 12 - 7), weeks.Min().ToString());
        Assert.True(weeks.Max() < today, weeks.Max().ToString());
    }

    [Fact]
    public async Task InvoiceNumbers_AreConsecutiveWithNoGaps_AndVoidKeepsItsNumber()
    {
        await using var db = _data.NewContext();

        var numbers = (await db.Invoice.AsNoTracking().Where(i => i.InvoiceNumber != null).Select(i => i.InvoiceNumber!).ToListAsync()).OrderBy(x => x).ToList();

        Assert.NotEmpty(numbers);
        Assert.Equal(Enumerable.Range(1, numbers.Count).Select(n => $"INV-2026-{n:D5}"), numbers);
        Assert.Contains(await db.Invoice.AsNoTracking().Where(i => i.Status == InvoiceStatusConstants.Void).ToListAsync(), i => i.InvoiceNumber != null);
    }

    [Fact]
    public async Task EveryInvoice_ReconcilesToItsLines_AndNothingIsInvoicedTwice()
    {
        await using var db = _data.NewContext();

        var live = await db.InvoiceLine.AsNoTracking().Where(l => l.Invoice.Status != InvoiceStatusConstants.Void && l.Invoice.Status != InvoiceStatusConstants.Draft && l.TimesheetId != null && l.Kind == InvoiceLineKindConstants.Time)
            .Select(l => new { l.TimesheetId, l.InvoiceId }).Distinct().ToListAsync();

        Assert.NotEmpty(live);
        Assert.Equal(live.Count, live.Select(x => x.TimesheetId).Distinct().Count()); // a timesheet is on exactly one live invoice
        Assert.True(await db.InvoiceLine.AsNoTracking().AllAsync(l => l.Amount == Math.Round(l.Amount, 2)));
    }

    [Fact]
    public async Task PayrollBatches_AreExported_AndTheSecondCarriesTheAdjustment()
    {
        await using var db = _data.NewContext();

        var batches = await db.PayrollBatch.AsNoTracking().OrderBy(b => b.PeriodStart).ToListAsync();
        var lines = await db.PayrollBatchLine.AsNoTracking().ToListAsync();

        Assert.Equal(2, batches.Count);
        Assert.All(batches, b => Assert.Equal(PayrollBatchStatusConstants.Exported, b.Status));
        Assert.True(batches[0].PeriodEnd < batches[1].PeriodStart);
        Assert.Contains(lines, l => l.Kind == PayrollLineKindConstants.Adjustment && l.PayrollBatchId == batches[1].Id && l.Amount < 0);
        Assert.Contains(lines, l => l.Kind == PayrollLineKindConstants.Expense);
    }

    [Fact]
    public async Task PeopleAndPay_AreCredible()
    {
        await using var db = _data.NewContext();

        var users = await db.AppUser.AsNoTracking().ToListAsync();
        var lines = await db.CalculatedLine.AsNoTracking().ToListAsync();

        // Everyone but the two invited accounts signs in with the documented demo password.
        Assert.All(users.Where(u => u.PasswordHash != string.Empty), u => Assert.True(PasswordHasher.Verify(MockDataGenerator.DemoPassword, u.PasswordHash), u.Email));
        Assert.Equal(users.Count, users.Select(u => u.Email).Distinct().Count());
        Assert.Contains(users, u => u.Role == UserRoleConstants.Admin);
        Assert.Contains(lines, l => l.RateType == RateTypeConstants.Overtime);
        Assert.Contains(lines, l => l.RateType == RateTypeConstants.Holiday);
        Assert.Contains(lines, l => l.RateType == RateTypeConstants.DoubleTime);
        Assert.All(lines, l => Assert.True(l.BillAmount >= l.PayAmount, "bill is never below pay"));
    }

    [Fact]
    public async Task SameSeedSameDay_GivesTheSameTotals_ADifferentSeedDoesNot()
    {
        var (a, first) = await GeneratedData.Generate(1);
        var (b, second) = await GeneratedData.Generate(1);
        var (c, other) = await GeneratedData.Generate(2);
        a.Dispose(); b.Dispose(); c.Dispose();

        Assert.Equal((first.Timesheets, first.ShiftEntries, first.InvoicedTotal, first.PayrollTotal), (second.Timesheets, second.ShiftEntries, second.InvoicedTotal, second.PayrollTotal));
        Assert.NotEqual(first.PayrollTotal, other.PayrollTotal);
    }

    [Fact]
    public async Task EveryAssignment_HasShiftPatterns_AndEveryFacilityABreak()
    {
        await using var db = _data.Provider.CreateScope().ServiceProvider.GetRequiredService<DataContext>();

        var withoutPatterns = await db.Assignment.AsNoTracking().CountAsync(a => !db.ShiftTemplate.Any(t => t.AssignmentId == a.Id));
        var breaks = await db.Facility.AsNoTracking().Select(f => f.DefaultBreakMinutes).Distinct().ToListAsync();

        Assert.Equal(0, withoutPatterns);
        Assert.Contains(45, breaks);
        Assert.Contains(30, breaks);
    }

    [Fact]
    public async Task ClockPunches_StandBehindSomeShifts_WithEveryKindOfLocation()
    {
        using var db = _data.NewContext();
        var punches = await db.ClockPunch.AsNoTracking().ToListAsync();

        Assert.Equal(_data.Summary.ClockPunches, punches.Count);
        Assert.NotEmpty(punches);
        Assert.Contains(punches, x => x.LocationStatus == ClockLocationConstants.Inside);
        Assert.Contains(punches, x => x.LocationStatus == ClockLocationConstants.Outside);
        Assert.Contains(punches, x => x.LocationStatus == ClockLocationConstants.NotShared);
        Assert.All(punches.Where(x => x.Kind == ClockPunchKindConstants.ClockOut), x => Assert.NotNull(x.ShiftEntryId));
        Assert.True(await db.Facility.AllAsync(x => x.Latitude != null && x.Longitude != null && x.GeofenceMeters >= 300), "every demo facility has a geofence");
    }

    [Fact]
    public async Task PaperTimesheetScans_AreAttachedToSomeRecentWeeks_AndStoredUnread()
    {
        using var db = _data.NewContext();
        var scans = await db.TimesheetDocument.AsNoTracking().Select(x => new { x.ContentType, x.SizeBytes, x.ExtractionStatus, x.ExtractionMessage }).ToListAsync();

        Assert.Equal(_data.Summary.TimesheetScans, scans.Count);
        Assert.NotEmpty(scans);
        Assert.All(scans, x => Assert.Equal("image/png", x.ContentType));
        Assert.All(scans, x => Assert.Equal(DocumentExtractionStatusConstants.NotAttempted, x.ExtractionStatus));
    }

    [Fact]
    public async Task Credentials_CoverEveryClinician_SomeExpireSoon_AndSomeAreWaitingForACheck()
    {
        using var db = _data.NewContext();
        var credentials = await db.ClinicianCredential.AsNoTracking().Include(x => x.CredentialType).ToListAsync();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        Assert.Equal(_data.Summary.Credentials, credentials.Count);
        var clinicians = await db.Clinician.CountAsync();
        Assert.Equal(clinicians, credentials.Count(x => x.CredentialType.Name == "BLS"));
        Assert.Contains(credentials, x => x.ExpiresDate <= today.AddDays(30));
        Assert.Contains(credentials, x => x.VerifiedTimestamp is null && x.Content is not null);
        Assert.All(credentials.Where(x => x.CredentialType.RequiresState), x => Assert.Equal(2, x.State!.Length));
        Assert.Contains(await db.Facility.ToListAsync(), x => x.CredentialGate == CredentialGateConstants.Warn);
        Assert.True(await db.CredentialRequirement.AnyAsync());
    }

    [Fact]
    public async Task PayrollBatches_ExportInEveryLayout_WithoutAnythingToFix()
    {
        using var db = _data.NewContext();
        var batches = await db.PayrollBatch.AsNoTracking().Include(x => x.PayrollBatchLineList).ToListAsync();

        foreach (var batch in batches)
        {
            var context = await PayrollExportLoader.Load(db, batch);
            var adp = new AdpWorkforceNowLayout().Build(context);

            Assert.True(adp.Problems.Count == 0, string.Join(" | ", adp.Problems));
            Assert.NotEmpty(adp.Rows);
            Assert.Equal("PRNRFEPI.csv", adp.FileName);
        }

        var bills = new ContractorPaymentsLayout().Build(await PayrollExportLoader.Load(db, batches[0]));
        Assert.Empty(bills.Problems);
        Assert.NotEmpty(bills.Rows);
    }

    [Fact]
    public async Task SubmittedTimesheets_CarryFlags_AndSomeAreClean()
    {
        using var db = _data.NewContext();

        var flagged = await db.TimesheetFlag.Select(x => x.TimesheetId).Distinct().CountAsync();
        var submitted = await db.Timesheet.CountAsync(x => x.SubmittedTimestamp != null);

        Assert.True(flagged > 0);
        Assert.True(flagged < submitted);
        Assert.Contains(await db.TimesheetFlag.ToListAsync(), x => x.Kind == TimesheetFlagKindConstants.NoBreak);
    }

    [Fact]
    public async Task ApproverTools_HaveBackupsADelegationAndATextApprovalFacility()
    {
        using var db = _data.NewContext();

        Assert.Equal(_data.Summary.BackupApprovers, await db.FacilityApprover.CountAsync(x => x.IsBackup));
        Assert.True(_data.Summary.BackupApprovers > 0);
        Assert.Equal(_data.Summary.Delegations, await db.ApproverDelegation.CountAsync());
        Assert.True(_data.Summary.Delegations > 0);
        Assert.Contains(await db.Facility.ToListAsync(), x => x.SmsReplyApproval);
        Assert.Contains(await db.Facility.ToListAsync(), x => !x.SmsReplyApproval);
    }

    [Fact]
    public async Task Assignments_HaveAccountManagers_AndSomeHaveNone()
    {
        using var db = _data.NewContext();
        var managers = await db.AppUser.Where(x => x.Role == UserRoleConstants.AccountManager).ToListAsync();
        var assignments = await db.Assignment.ToListAsync();

        Assert.Equal(3, managers.Count);
        Assert.Contains(assignments, x => x.AccountManagerUserId == null);
        Assert.All(assignments.Where(x => x.AccountManagerUserId != null), x => Assert.Contains(managers, m => m.Id == x.AccountManagerUserId));
        Assert.True(assignments.Where(x => x.AccountManagerUserId != null).Select(x => x.AccountManagerUserId).Distinct().Count() > 1);
    }

    [Fact]
    public async Task OverviewSummary_CoversTheGeneratedData()
    {
        using var scope = _data.Provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataContext>();
        var admin = await db.AppUser.FirstAsync(x => x.Role == UserRoleConstants.Admin);
        scope.ServiceProvider.GetRequiredService<UserContextModel>().UserId = admin.Id;

        var summary = await scope.ServiceProvider.GetRequiredService<IReportService>().GetSummary(new ReportSummaryFilterModel { Weeks = 12 });

        Assert.NotNull(summary.Margin);
        Assert.NotEmpty(summary.Margin!.ByFacility);
        Assert.NotEmpty(summary.Margin.ByAccountManager);
        Assert.NotNull(summary.CashForecast);
        Assert.NotEmpty(summary.CashForecast!.Buckets);
        Assert.NotNull(summary.Dso);
        Assert.NotNull(summary.RevenueAtRisk);
        Assert.NotEmpty(summary.CycleTime.Steps);
        Assert.NotNull(summary.CredentialsExpiring);
    }

    [Fact]
    public async Task AuditTrail_HoldsTheChangesTheGeneratorMadeThroughTheServices()
    {
        using var db = _data.NewContext();
        var actions = await db.AuditEvent.Select(x => x.Action).Distinct().ToListAsync();

        Assert.Contains(AuditActionConstants.RateCardCreated, actions);
        Assert.Contains(AuditActionConstants.InvoiceIssued, actions);
        Assert.Contains(AuditActionConstants.PayrollExported, actions);
        Assert.Contains(AuditActionConstants.UserCreated, actions);
        Assert.All(await db.AuditEvent.ToListAsync(), x =>
        {
            Assert.NotEqual(string.Empty, x.ActorName);
            Assert.NotEqual(Guid.Empty, x.EntityId);
        });

        using var scope = _data.Provider.CreateScope();
        var admin = await scope.ServiceProvider.GetRequiredService<DataContext>().AppUser.FirstAsync(x => x.Role == UserRoleConstants.Admin);
        scope.ServiceProvider.GetRequiredService<UserContextModel>().UserId = admin.Id;
        var trail = await scope.ServiceProvider.GetRequiredService<IAuditService>().List(new AuditQueryModel { PageSize = 100 });

        Assert.True(trail.TotalItems > 100, $"{trail.TotalItems} entries");
        var audit = scope.ServiceProvider.GetRequiredService<IAuditService>();
        foreach (var source in new[] { AuditSourceConstants.Approval, AuditSourceConstants.Attestation, AuditSourceConstants.Change })
            Assert.True((await audit.List(new AuditQueryModel { Source = source, PageSize = 1 })).TotalItems > 0, source.ToString());
    }

    [Fact]
    public async Task WeeklyDigest_ReadsTheDemoData_ForAdminAndBilling()
    {
        using var scope = _data.Provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataContext>();
        var digests = scope.ServiceProvider.GetRequiredService<IDigestService>();

        foreach (var role in new[] { UserRoleConstants.Admin, UserRoleConstants.Billing })
        {
            var user = await db.AppUser.FirstAsync(x => x.Role == role);
            scope.ServiceProvider.GetRequiredService<UserContextModel>().UserId = user.Id;
            var digest = await digests.Get();

            Assert.Contains(digest.Kpis, x => x.Label == "Billed" && x.Value.StartsWith('$'));
            Assert.NotEmpty(digest.TopMargin);
            Assert.NotEmpty(digest.CashForecast);
            Assert.True(digest.TopMargin.Count <= 5 && digest.BottomMargin.Count <= 5);
            Assert.DoesNotContain(digest.TopMargin.Select(x => x.Name), digest.BottomMargin.Select(x => x.Name).Contains);
        }

        var optedIn = await db.NotificationPreference.AnyAsync(x => x.Kind == NotificationKindConstants.WeeklyDigest && x.EmailOn);
        Assert.True(optedIn);
    }

    [Fact]
    public async Task Earnings_ShowAClinicianTheirYearAndTheNextFriday()
    {
        using var scope = _data.Provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataContext>();
        var withPay = await db.Timesheet.Where(x => x.Status == TimesheetStatusConstants.Approved || x.Status == TimesheetStatusConstants.Invoiced)
            .Select(x => x.Assignment.Clinician.AppUserId).FirstAsync();
        scope.ServiceProvider.GetRequiredService<UserContextModel>().UserId = withPay!.Value;

        var earnings = await scope.ServiceProvider.GetRequiredService<IEarningsService>().Get();

        Assert.NotNull(earnings.NextPayDate);
        Assert.Equal(NodaTime.IsoDayOfWeek.Friday, earnings.NextPayDate!.Value.DayOfWeek);
        Assert.True(earnings.YearToDateGross > 0);
        Assert.NotEmpty(earnings.YearToDate);
        Assert.NotEmpty(earnings.Weeks);
    }

    [Fact]
    public async Task FacilityPortal_ShowsAnApproverTheirFacilitySpendAndClinicians()
    {
        using var scope = _data.Provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataContext>();
        var approverId = await db.FacilityApprover.Where(x => !x.IsBackup && x.AppUser.Role == UserRoleConstants.Approver)
            .Select(x => x.AppUserId).FirstAsync();
        scope.ServiceProvider.GetRequiredService<UserContextModel>().UserId = approverId;

        var service = scope.ServiceProvider.GetRequiredService<IFacilityPortalService>();
        var portal = await service.Get(new FacilityPortalQueryModel());
        var weeks = await service.ListWeeks(new FacilityPortalListQueryModel { PageSize = 25 });
        var clinicians = await service.ListClinicians(new FacilityPortalListQueryModel { PageSize = 25 });

        Assert.Single(portal.Facilities);
        Assert.Equal(12, weeks.TotalItems);
        Assert.NotEmpty(clinicians.Items);
        Assert.All(clinicians.Items, c => Assert.Equal(portal.Facilities[0].Name, c.FacilityName));
    }

    [Fact]
    public async Task DemoInbox_HoldsAnApprovalEmailForTheDemoApprover()
    {
        using var scope = _data.Provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DataContext>();
        var approver = await db.AppUser.SingleAsync(x => x.Email == "approver1@example.test");

        var mine = await db.NotificationMessage
            .Where(x => x.RecipientUserId == approver.Id && x.Kind == NotificationKindConstants.ApprovalRequested && x.Channel == NotificationChannelConstants.Email)
            .CountAsync();

        Assert.True(mine > 0, "the public site's See the inbox button opens the newest approval email of approver1");
    }

    [Fact]
    public async Task Generating_IntoANonEmptyDatabase_ClearsItFirst()
    {
        // A database of its own: this test wipes it, and the shared one is read by the other tests.
        var (provider, _) = await GeneratedData.Generate(1);
        using var owned = provider;

        using (var scope = provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DataContext>();
            (await db.Facility.FirstAsync()).Name = "Left over from before";
            await db.SaveChangesAsync();
        }

        await new MockDataGenerator(provider).Generate(new MockDataOptions { Seed = 1 });

        using var check = provider.CreateScope();
        var after = check.ServiceProvider.GetRequiredService<DataContext>();
        Assert.False(await after.Facility.AnyAsync(x => x.Name == "Left over from before"));
        Assert.Equal(10, await after.Facility.CountAsync());
    }
}
