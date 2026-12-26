using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Delegation.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Delegation.Services;
using Nullref.Timesheets.DataStorage.Services.Core.RecurringJobs;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>Approver tools (Step 39): out of office, backups and escalation, bulk approve, and approving by text.</summary>
public class ApproverToolsTests
{
    private static readonly DateOnly Today = new(2026, 10, 14);
    private const string Phone = "+12025550143";

    private static async Task<ApproverDelegation> Delegate(Scenario s, DateOnly start, DateOnly end, Guid? facilityId = null)
    {
        var item = new ApproverDelegation { FromUserId = s.Approver.Id, ToUserId = s.OtherApprover.Id, FacilityId = facilityId, StartDate = start, EndDate = end };
        s.Context.ApproverDelegation.Add(item);
        await s.Context.SaveChangesAsync();
        return item;
    }

    private static ApprovalReminderJob Job(Scenario s) => ActivatorUtilities.CreateInstance<ApprovalReminderJob>(s.Harness.Get<IServiceProvider>());

    private static async Task<Guid> Submitted(Scenario s, LocalDate? week = null)
    {
        var id = (await s.FilledTimesheet(weekStart: week)).TimesheetId;
        await s.Submit(id);
        return id;
    }

    /// <summary>Pretends the timesheet was submitted <paramref name="days"/> days ago and that its links are old enough for the next reminder.</summary>
    private static async Task Age(Scenario s, Guid id, double days)
    {
        var sheet = await s.Context.Timesheet.FirstAsync(x => x.Id == id);
        sheet.SubmittedTimestamp = ServiceHarness.Now.AddDays(-days);
        foreach (var link in await s.Context.ApprovalLink.Where(x => x.TimesheetId == id).ToListAsync())
            link.ExpiresTimestamp = link.ExpiresTimestamp.AddDays(-3);
        await s.Context.SaveChangesAsync();
    }

    private static Task<List<Guid>> AskedOf(Scenario s, Guid id)
        => s.Context.ApprovalLink.Where(x => x.TimesheetId == id).Select(x => x.ApproverUserId).Distinct().ToListAsync();

    // ---- delegation window ----

    [Theory]
    [InlineData(2026, 10, 13, false)]
    [InlineData(2026, 10, 14, true)]
    [InlineData(2026, 10, 16, true)]
    [InlineData(2026, 10, 17, false)]
    public async Task ADelegation_IsInEffect_FromTheFirstDayThroughTheLastDay(int year, int month, int day, bool expected)
    {
        using var s = await Scenario.Create();
        await Delegate(s, new DateOnly(2026, 10, 14), new DateOnly(2026, 10, 16));

        var facilities = await ApproverScope.FacilitiesFor(s.Context, s.OtherApprover.Id, new DateOnly(year, month, day));

        Assert.Equal(expected, facilities.Contains(s.Facility.Id));
        Assert.Contains(s.OtherFacility.Id, facilities);
    }

    [Fact]
    public async Task ADelegationForOneFacility_CoversOnlyThatFacility()
    {
        using var s = await Scenario.Create();
        s.Context.FacilityApprover.Add(new FacilityApprover { FacilityId = s.OtherFacility.Id, AppUserId = s.Approver.Id });
        await Delegate(s, Today, Today, s.Facility.Id);

        var facilities = await ApproverScope.FacilitiesFor(s.Context, s.OtherApprover.Id, Today);

        Assert.Contains(s.Facility.Id, facilities);
        Assert.Single(facilities, s.OtherFacility.Id);
    }

    [Fact]
    public async Task ATimesheetSubmittedDuringTheWindow_IsAskedOfBothApprovers()
    {
        using var s = await Scenario.Create();
        await Delegate(s, Today, Today.AddDays(2));

        var id = await Submitted(s);

        var asked = await AskedOf(s, id);
        Assert.Contains(s.Approver.Id, asked);
        Assert.Contains(s.OtherApprover.Id, asked);
    }

    [Fact]
    public async Task ATimesheetSubmittedOutsideTheWindow_IsAskedOfTheApproverOnly()
    {
        using var s = await Scenario.Create();
        await Delegate(s, Today.AddDays(1), Today.AddDays(2));

        var id = await Submitted(s);

        Assert.Equal([s.Approver.Id], await AskedOf(s, id));
    }

    [Fact]
    public async Task TheStandIn_CanDecideTheTimesheet_OnlyWhileTheWindowLasts()
    {
        using var s = await Scenario.Create();
        var id = await Submitted(s);
        s.Harness.SignInAs(s.OtherApprover);
        var approvals = s.Harness.Get<IApprovalService>();
        await Assert.ThrowsAsync<EntityNotFoundException>(() => approvals.Approve(id, s.Approval));

        var item = await Delegate(s, Today, Today);
        var result = await approvals.Approve(id, s.Approval);

        Assert.Equal(TimesheetStatusConstants.Approved, result.Status);
        Assert.NotNull(item);
    }

    [Fact]
    public async Task AnEndedDelegation_GivesTheStandInNothing()
    {
        using var s = await Scenario.Create();
        await Delegate(s, Today.AddDays(-5), Today.AddDays(-1));
        var id = await Submitted(s);
        s.Harness.SignInAs(s.OtherApprover);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => s.Harness.Get<IApprovalService>().Approve(id, s.Approval));
    }

    [Fact]
    public async Task TheStandInsEmailedLink_Works_DuringTheWindow()
    {
        using var s = await Scenario.Create();
        await Delegate(s, Today, Today);
        var id = await Submitted(s);
        var code = await s.Context.ApprovalLink.Where(x => x.TimesheetId == id && x.ApproverUserId == s.OtherApprover.Id).Select(x => x.ShortCode).FirstAsync();

        var result = await s.Harness.Get<IApprovalLinkService>().Approve(code!, s.Approval);

        Assert.Equal(TimesheetStatusConstants.Approved, result.Status);
        Assert.Equal(s.OtherApprover.DisplayName, (await s.Context.ApprovalEvent.FirstAsync(x => x.TimesheetId == id && x.EventType == ApprovalEventTypeConstants.Approved)).ActorName);
    }

    [Fact]
    public async Task SettingUpADelegation_IsCheckedAndOnlyTheOwnerCanRemoveIt()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Approver);
        var service = s.Harness.Get<IDelegationService>();
        CreateDelegationModel Model(Guid to, Guid? facility = null, int days = 2) => new() { ToUserId = to, FacilityId = facility, StartDate = new LocalDate(2026, 10, 14), EndDate = new LocalDate(2026, 10, 14).PlusDays(days) };

        await Assert.ThrowsAsync<RequestValidationException>(() => service.Create(Model(s.Approver.Id)));
        await Assert.ThrowsAsync<RequestValidationException>(() => service.Create(Model(s.Billing.Id)));
        await Assert.ThrowsAsync<RequestValidationException>(() => service.Create(Model(s.OtherApprover.Id, s.OtherFacility.Id)));
        await Assert.ThrowsAsync<RequestValidationException>(() => service.Create(Model(s.OtherApprover.Id, null, 91)));
        await Assert.ThrowsAsync<RequestValidationException>(() => service.Create(new CreateDelegationModel
            { ToUserId = s.OtherApprover.Id, StartDate = new LocalDate(2026, 10, 1), EndDate = new LocalDate(2026, 10, 10) }));

        var created = await service.Create(Model(s.OtherApprover.Id));
        Assert.True(created.IsInEffect);
        Assert.True(created.IsMine);
        await Assert.ThrowsAsync<RequestValidationException>(() => service.Create(Model(s.OtherApprover.Id, null, 1)));

        s.Harness.SignInAs(s.OtherApprover);
        var theirs = Assert.Single(await service.List());
        Assert.False(theirs.IsMine);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.Delete(created.DelegationId));

        s.Harness.SignInAs(s.Approver);
        await service.Delete(created.DelegationId);
        Assert.Empty(await service.List());
    }

    [Fact]
    public async Task OnlyAnApprover_CanHandOver()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Admin);

        await Assert.ThrowsAsync<ForbiddenException>(() => s.Harness.Get<IDelegationService>().ListCandidates());
    }

    // ---- backups and escalation ----

    private static async Task<AppUser> Backup(Scenario s)
    {
        var user = new AppUser { Email = $"backup-{Guid.NewGuid():N}@example.com", DisplayName = "Backup", Role = UserRoleConstants.Approver, IsActive = true, PasswordHash = "unused" };
        s.Context.AppUser.Add(user);
        s.Context.FacilityApprover.Add(new FacilityApprover { FacilityId = s.Facility.Id, AppUserId = user.Id, IsBackup = true });
        await s.Context.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task TheEscalationTimeline_PrimaryAtTwoDays_BackupAtFour_AccountManagerAtSix()
    {
        using var s = await Scenario.Create();
        var backup = await Backup(s);
        var manager = new AppUser { Email = "am@example.com", DisplayName = "Manager", Role = UserRoleConstants.AccountManager, IsActive = true, PasswordHash = "unused" };
        s.Context.AppUser.Add(manager);
        await s.Context.SaveChangesAsync();
        var id = await Submitted(s);

        // Day 0: the backup is not asked.
        Assert.Equal([s.Approver.Id], await AskedOf(s, id));

        // Day 1: too early for a reminder.
        await Age(s, id, 1);
        await Job(s).Process();
        Assert.Equal(1, await s.Context.ApprovalLink.CountAsync(x => x.TimesheetId == id));

        // Day 3: the primary is reminded, the backup still is not.
        await Age(s, id, 3);
        await Job(s).Process();
        Assert.Equal(2, await s.Context.ApprovalLink.CountAsync(x => x.TimesheetId == id));
        Assert.DoesNotContain(backup.Id, await AskedOf(s, id));

        // Day 5: the backup is asked too, and nobody has been alerted.
        await Age(s, id, 5);
        await Job(s).Process();
        Assert.Contains(backup.Id, await AskedOf(s, id));
        Assert.Empty(await s.Context.NotificationMessage.Where(x => x.Kind == NotificationKindConstants.ApprovalEscalated).ToListAsync());

        // Day 7: the account manager hears about it, once.
        await Age(s, id, 7);
        await Job(s).Process();
        await Age(s, id, 8);
        await Job(s).Process();
        var alerts = await s.Context.NotificationMessage.Where(x => x.Kind == NotificationKindConstants.ApprovalEscalated).ToListAsync();
        var alert = Assert.Single(alerts);
        Assert.Equal(manager.Id, alert.RecipientUserId);
        Assert.Equal(id, alert.RelatedEntityId);
    }

    [Fact]
    public async Task ADecidedTimesheet_IsNotEscalated()
    {
        using var s = await Scenario.Create();
        s.Context.AppUser.Add(new AppUser { Email = "am@example.com", DisplayName = "Manager", Role = UserRoleConstants.AccountManager, IsActive = true, PasswordHash = "unused" });
        await s.Context.SaveChangesAsync();
        var id = await s.ApprovedWeek();
        (await s.Context.Timesheet.FirstAsync(x => x.Id == id)).SubmittedTimestamp = ServiceHarness.Now.AddDays(-10);
        await s.Context.SaveChangesAsync();

        Assert.Equal(0, await Job(s).Escalate());
    }

    [Fact]
    public async Task AFacilityWithOnlyBackups_AsksThemFromTheStart()
    {
        using var s = await Scenario.Create();
        var backup = await Backup(s);
        foreach (var link in await s.Context.FacilityApprover.Where(x => x.AppUserId == s.Approver.Id).ToListAsync())
            link.IsActive = false;
        await s.Context.SaveChangesAsync();

        var id = await Submitted(s);

        Assert.Equal([backup.Id], await AskedOf(s, id));
    }

    // ---- bulk approve ----

    [Fact]
    public async Task ApproveMany_DecidesEachOnItsOwn_AndReportsTheOnesItCannot()
    {
        using var s = await Scenario.Create();
        var first = await Submitted(s);
        var second = await Submitted(s, Scenario.Monday.PlusWeeks(-1));
        var draft = (await s.FilledTimesheet(weekStart: Scenario.Monday.PlusWeeks(-2))).TimesheetId;
        s.Harness.SignInAs(s.Approver);

        var result = await s.Harness.Get<IApprovalService>().ApproveMany(new ApproveManyModel { TimesheetIds = [draft, first, second, first] });

        Assert.Equal(2, result.Approved.Count);
        Assert.Contains(first, result.Approved);
        Assert.Contains(second, result.Approved);
        var failed = Assert.Single(result.Failed);
        Assert.Equal(draft, failed.TimesheetId);
        Assert.False(string.IsNullOrWhiteSpace(failed.Message));
        Assert.All(new[] { first, second }, id => Assert.Equal(TimesheetStatusConstants.Approved, s.Context.Timesheet.Single(x => x.Id == id).Status));
        Assert.Equal(TimesheetStatusConstants.Draft, s.Context.Timesheet.Single(x => x.Id == draft).Status);
        Assert.Equal(2, await s.Context.ApprovalEvent.CountAsync(x => x.EventType == ApprovalEventTypeConstants.Approved));
        Assert.Equal(2, await s.Context.TimesheetAttestation.CountAsync(x => x.Role == AttestationRoleConstants.Approver));
    }

    [Fact]
    public async Task ApproveMany_OfATimesheetAtAnotherFacility_ChangesNothing()
    {
        using var s = await Scenario.Create();
        var id = await Submitted(s);
        s.Harness.SignInAs(s.OtherApprover);

        var result = await s.Harness.Get<IApprovalService>().ApproveMany(new ApproveManyModel { TimesheetIds = [id] });

        Assert.Empty(result.Approved);
        Assert.Single(result.Failed);
        Assert.Equal(TimesheetStatusConstants.Submitted, s.Context.Timesheet.Single(x => x.Id == id).Status);
    }

    [Fact]
    public async Task ApproveMany_WhereTheFacilityWantsASignature_NeedsTheNameForEach()
    {
        using var s = await Scenario.Create();
        s.Facility.ApproverAttestation = true;
        await s.Context.SaveChangesAsync();
        var id = await Submitted(s);
        s.Harness.SignInAs(s.Approver);
        var service = s.Harness.Get<IApprovalService>();

        var without = await service.ApproveMany(new ApproveManyModel { TimesheetIds = [id] });
        Assert.Single(without.Failed);
        Assert.Equal(TimesheetStatusConstants.Submitted, s.Context.Timesheet.Single(x => x.Id == id).Status);

        var with = await service.ApproveMany(new ApproveManyModel { TimesheetIds = [id], FullName = s.Approver.DisplayName });
        Assert.Equal([id], with.Approved);
    }

    // ---- approving by text ----

    private static async Task Enable(Scenario s, bool facility = true, bool optIn = true)
    {
        s.Facility.SmsReplyApproval = facility;
        s.Approver.PhoneE164 = Phone;
        s.Approver.SmsOptInTimestamp = optIn ? ServiceHarness.Now : null;
        await s.Context.SaveChangesAsync();
    }

    private static IApprovalTextReplier Replier(Scenario s) => s.Harness.Get<IApprovalTextReplier>();

    [Fact]
    public async Task AYes_FromTheApprover_WithOneRequestWaiting_ApprovesIt()
    {
        using var s = await Scenario.Create();
        await Enable(s);
        var id = await Submitted(s);

        var reply = await Replier(s).Reply(Phone, " yes ");

        Assert.StartsWith("Approved: Casey Nurse", reply);
        Assert.Equal(TimesheetStatusConstants.Approved, s.Context.Timesheet.Single(x => x.Id == id).Status);
        Assert.Equal(s.Approver.Id, (await s.Context.ApprovalEvent.FirstAsync(x => x.TimesheetId == id && x.EventType == ApprovalEventTypeConstants.Approved)).ActorUserId);
        Assert.Contains(await s.Context.NotificationMessage.ToListAsync(), m => m.Kind == NotificationKindConstants.TimesheetApproved && m.RecipientUserId == s.ClinicianUser.Id);
    }

    [Fact]
    public async Task AYes_FromAnUnknownNumber_DoesNothing()
    {
        using var s = await Scenario.Create();
        await Enable(s);
        var id = await Submitted(s);

        Assert.Null(await Replier(s).Reply("+12025550199", "YES"));

        Assert.Equal(TimesheetStatusConstants.Submitted, s.Context.Timesheet.Single(x => x.Id == id).Status);
    }

    [Fact]
    public async Task AYes_FromAnApproverWhoNeverAgreedToTexts_DoesNothing()
    {
        using var s = await Scenario.Create();
        await Enable(s, optIn: false);
        var id = await Submitted(s);

        Assert.Null(await Replier(s).Reply(Phone, "YES"));

        Assert.Equal(TimesheetStatusConstants.Submitted, s.Context.Timesheet.Single(x => x.Id == id).Status);
    }

    [Fact]
    public async Task AYes_WithTwoRequestsWaiting_ApprovesNeither_AndPointsToTheApprovalsPage()
    {
        using var s = await Scenario.Create();
        await Enable(s);
        var first = await Submitted(s);
        var second = await Submitted(s, Scenario.Monday.PlusWeeks(-1));

        var reply = await Replier(s).Reply(Phone, "YES");

        Assert.Contains("2 timesheets", reply);
        Assert.Contains("/approvals", reply);
        Assert.All(new[] { first, second }, id => Assert.Equal(TimesheetStatusConstants.Submitted, s.Context.Timesheet.Single(x => x.Id == id).Status));
    }

    [Fact]
    public async Task AYes_WhenTheFacilityHasNotSwitchedItOn_DoesNothing()
    {
        using var s = await Scenario.Create();
        await Enable(s, facility: false);
        var id = await Submitted(s);

        var reply = await Replier(s).Reply(Phone, "YES");

        Assert.Contains("Nothing is waiting", reply);
        Assert.Equal(TimesheetStatusConstants.Submitted, s.Context.Timesheet.Single(x => x.Id == id).Status);
    }

    [Fact]
    public async Task AYes_WhereTheFacilityWantsASignedName_IsNotAnApproval()
    {
        using var s = await Scenario.Create();
        await Enable(s);
        s.Facility.ApproverAttestation = true;
        await s.Context.SaveChangesAsync();
        var id = await Submitted(s);

        var reply = await Replier(s).Reply(Phone, "YES");

        Assert.Contains("sign", reply);
        Assert.Equal(TimesheetStatusConstants.Submitted, s.Context.Timesheet.Single(x => x.Id == id).Status);
    }

    [Theory]
    [InlineData("NO")]
    [InlineData("yes please approve everything")]
    [InlineData("")]
    public async Task AnythingButYes_IsIgnored(string body)
    {
        using var s = await Scenario.Create();
        await Enable(s);
        var id = await Submitted(s);

        Assert.Null(await Replier(s).Reply(Phone, body));

        Assert.Equal(TimesheetStatusConstants.Submitted, s.Context.Timesheet.Single(x => x.Id == id).Status);
    }
}
