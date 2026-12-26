using Microsoft.Extensions.DependencyInjection;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Services;
using Nullref.Timesheets.DataStorage.Services.Core.RecurringJobs;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>The pure rule that decides which required credentials did not cover a worked day (Step 38).</summary>
public class CredentialRulesTests
{
    private static readonly Guid Rn = Guid.NewGuid();
    private static readonly Guid Bls = Guid.NewGuid();
    private static readonly CredentialNeed NeedRn = new(Rn, "RN licence", true);
    private static readonly CredentialNeed NeedBls = new(Bls, "BLS", false);
    private static readonly DateOnly[] Week = Enumerable.Range(5, 5).Select(d => new DateOnly(2026, 10, d)).ToArray();

    [Fact]
    public void ACredentialValidThroughTheWeek_LeavesNoGap()
        => Assert.Empty(CredentialRules.Gaps(Week, [NeedRn], [new(Rn, "IL", new DateOnly(2025, 1, 1), new DateOnly(2026, 10, 9))], "IL"));

    [Fact]
    public void ACredentialWithNoExpiry_CoversEveryDay()
        => Assert.Empty(CredentialRules.Gaps(Week, [NeedBls], [new(Bls, null, null, null)], "IL"));

    [Fact]
    public void ANeedWithNothingOnFile_IsMissing_AtTheFirstWorkedDay()
    {
        var gap = Assert.Single(CredentialRules.Gaps(Week, [NeedBls], [], "IL"));
        Assert.Equal(CredentialIssueKindConstants.Missing, gap.Kind);
        Assert.Equal(new DateOnly(2026, 10, 5), gap.Date);
        Assert.Contains("BLS is not on file", gap.Message);
    }

    [Fact]
    public void ACredentialThatExpiresMidWeek_NamesTheCredentialAndTheFirstUncoveredDate()
    {
        var gap = Assert.Single(CredentialRules.Gaps(Week, [NeedRn], [new(Rn, "IL", null, new DateOnly(2026, 10, 7))], "IL"));
        Assert.Equal(CredentialIssueKindConstants.Expired, gap.Kind);
        Assert.Equal(new DateOnly(2026, 10, 8), gap.Date);
        Assert.Equal("RN licence expired on 2026-10-07, so the shift on 2026-10-08 is not covered.", gap.Message);
    }

    [Fact]
    public void AStateLicenceForAnotherState_DoesNotCount()
    {
        var gap = Assert.Single(CredentialRules.Gaps(Week, [NeedRn], [new(Rn, "WI", null, null)], "IL"));
        Assert.Equal(CredentialIssueKindConstants.Missing, gap.Kind);
    }

    [Fact]
    public void ACredentialIssuedMidWeek_DoesNotCoverTheDaysBefore()
    {
        var gap = Assert.Single(CredentialRules.Gaps(Week, [NeedBls], [new(Bls, null, new DateOnly(2026, 10, 7), null)], "IL"));
        Assert.Equal(new DateOnly(2026, 10, 5), gap.Date);
    }

    [Fact]
    public void ARenewalCoversWhatTheOldOneDidNot()
        => Assert.Empty(CredentialRules.Gaps(Week, [NeedRn],
            [new(Rn, "IL", null, new DateOnly(2026, 10, 7)), new(Rn, "IL", new DateOnly(2026, 10, 7), new DateOnly(2028, 10, 7))], "IL"));

    [Fact]
    public void EachRequiredType_ReportsOnce_InNameOrder()
    {
        var gaps = CredentialRules.Gaps(Week, [NeedRn, NeedBls, NeedBls], [], "IL");
        Assert.Equal(["BLS", "RN licence"], gaps.Select(x => x.Name));
    }
}

public class CredentialTests
{
    private static async Task<(Guid Rn, Guid Bls)> Types(Scenario s)
    {
        s.Harness.SignInAs(s.Admin);
        var service = s.Harness.Get<ICredentialService>();
        var rn = await service.CreateType(new SaveCredentialTypeModel { Name = "RN licence", RequiresState = true });
        var bls = await service.CreateType(new SaveCredentialTypeModel { Name = "BLS" });
        return (rn.CredentialTypeId, bls.CredentialTypeId);
    }

    private static SaveCredentialModel Held(Guid typeId, LocalDate? expires, string? state = null)
        => new() { CredentialTypeId = typeId, State = state, Number = "123", IssuedDate = new LocalDate(2024, 1, 1), ExpiresDate = expires };

    private static string Text(RequestValidationException ex) => string.Join(" ", ex.Errors!.Values.SelectMany(x => x).Select(x => x.Message));

    private static readonly byte[] Pdf = "%PDF-1.4 credential"u8.ToArray();

    private static async Task Require(Scenario s, params Guid[] typeIds)
    {
        s.Harness.SignInAs(s.Admin);
        await s.Harness.Get<ICredentialService>().SaveFacilityRequirements(s.Facility.Id, new SaveCredentialRequirementsModel { CredentialTypeIds = typeIds.ToList() });
    }

    private static async Task<RequestValidationException> SubmitFails(Scenario s, Guid timesheetId)
    {
        s.Harness.SignInAs(s.ClinicianUser);
        return await Assert.ThrowsAsync<RequestValidationException>(() => s.Harness.Get<ITimesheetService>().Submit(timesheetId, s.Sign));
    }

    [Fact]
    public async Task TypeNames_AreUnique_IgnoringCase()
    {
        using var s = await Scenario.Create();
        await Types(s);

        var service = s.Harness.Get<ICredentialService>();
        await Assert.ThrowsAsync<RequestValidationException>(() => service.CreateType(new SaveCredentialTypeModel { Name = "bls" }));
    }

    [Fact]
    public async Task AClinician_CanListTypes_ButNotCreateThem()
    {
        using var s = await Scenario.Create();
        await Types(s);

        s.Harness.SignInAs(s.ClinicianUser);
        var service = s.Harness.Get<ICredentialService>();
        Assert.Equal(2, (await service.ListTypes()).Count);
        await Assert.ThrowsAsync<ForbiddenException>(() => service.CreateType(new SaveCredentialTypeModel { Name = "ACLS" }));
    }

    [Fact]
    public async Task AClinician_AddsTheirOwnCredential_UnverifiedUntilStaffCheckTheDocument()
    {
        using var s = await Scenario.Create();
        var (_, bls) = await Types(s);

        s.Harness.SignInAs(s.ClinicianUser);
        var service = s.Harness.Get<ICredentialService>();
        var added = await service.Add(s.Clinician.Id, Held(bls, new LocalDate(2027, 5, 1)));
        Assert.Null(added.VerifiedUtc);

        s.Harness.SignInAs(s.Admin);
        var noDocument = await Assert.ThrowsAsync<RequestValidationException>(() => service.Verify(added.CredentialId));
        Assert.Contains("document", Text(noDocument), StringComparison.OrdinalIgnoreCase);

        await service.AddDocument(added.CredentialId, new AddCredentialDocumentModel { FileName = "bls.pdf", ContentType = "application/pdf", Content = Pdf });
        var verified = await service.Verify(added.CredentialId);
        Assert.Equal("Admin", verified.VerifiedByName);
        Assert.NotNull(verified.VerifiedUtc);
        Assert.True(verified.HasDocument);
    }

    [Fact]
    public async Task ARenewalByTheClinician_NeedsToBeVerifiedAgain_ButStaffEditsKeepIt()
    {
        using var s = await Scenario.Create();
        var (_, bls) = await Types(s);
        s.Harness.SignInAs(s.Admin);
        var service = s.Harness.Get<ICredentialService>();
        var added = await service.Add(s.Clinician.Id, Held(bls, new LocalDate(2026, 11, 1)));
        await service.AddDocument(added.CredentialId, new AddCredentialDocumentModel { FileName = "bls.pdf", ContentType = "application/pdf", Content = Pdf });
        await service.Verify(added.CredentialId);

        var staffEdit = await service.Update(added.CredentialId, Held(bls, new LocalDate(2026, 12, 1)));
        Assert.NotNull(staffEdit.VerifiedUtc);

        s.Harness.SignInAs(s.ClinicianUser);
        var renewed = await service.Update(added.CredentialId, Held(bls, new LocalDate(2028, 12, 1)));
        Assert.Null(renewed.VerifiedUtc);
        Assert.Equal(new LocalDate(2028, 12, 1), renewed.ExpiresDate);
    }

    [Fact]
    public async Task ADocumentMustBeAPdfOrImage_ByItsBytes()
    {
        using var s = await Scenario.Create();
        var (_, bls) = await Types(s);
        s.Harness.SignInAs(s.Admin);
        var service = s.Harness.Get<ICredentialService>();
        var added = await service.Add(s.Clinician.Id, Held(bls, null));

        await Assert.ThrowsAsync<RequestValidationException>(() => service.AddDocument(added.CredentialId,
            new AddCredentialDocumentModel { FileName = "x.pdf", ContentType = "application/pdf", Content = "not a pdf"u8.ToArray() }));
    }

    [Fact]
    public async Task AStateLicence_NeedsAState()
    {
        using var s = await Scenario.Create();
        var (rn, _) = await Types(s);
        s.Harness.SignInAs(s.Admin);

        await Assert.ThrowsAsync<RequestValidationException>(() => s.Harness.Get<ICredentialService>().Add(s.Clinician.Id, Held(rn, null)));
    }

    [Fact]
    public async Task OnlyStaffWithTheRight_ManageCredentials_AndAClinicianSeesOnlyTheirOwn()
    {
        using var s = await Scenario.Create();
        var (_, bls) = await Types(s);
        var service = s.Harness.Get<ICredentialService>();

        s.Harness.SignInAs(s.Billing);
        await Assert.ThrowsAsync<ForbiddenException>(() => service.Add(s.Clinician.Id, Held(bls, null)));

        var other = new Clinician { FirstName = "Other", LastName = "Person", Email = "other@example.com" };
        s.Context.Clinician.Add(other);
        await s.Context.SaveChangesAsync();

        s.Harness.SignInAs(s.ClinicianUser);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.ListForClinician(other.Id));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.Add(other.Id, Held(bls, null)));
    }

    // ---- the gate ----

    [Fact]
    public async Task ASubmit_WithAnExpiredRequiredCredential_IsBlocked_NamingTheCredentialAndTheDate()
    {
        using var s = await Scenario.Create();
        var (rn, _) = await Types(s);
        await Require(s, rn);
        s.Harness.SignInAs(s.Admin);
        await s.Harness.Get<ICredentialService>().Add(s.Clinician.Id, Held(rn, new LocalDate(2026, 10, 7), "IL"));
        var timesheet = await s.FilledTimesheet();

        var error = await SubmitFails(s, timesheet.TimesheetId);

        Assert.Contains("RN licence expired on 2026-10-07", Text(error));
        Assert.Contains("2026-10-08", Text(error));
        Assert.Contains("CredentialIssues", error.Errors.Keys);
        Assert.Equal(TimesheetStatusConstants.Draft, (await s.Context.Timesheet.AsNoTracking().FirstAsync(x => x.Id == timesheet.TimesheetId)).Status);
    }

    [Fact]
    public async Task ASubmit_WithAMissingRequiredCredential_IsBlocked()
    {
        using var s = await Scenario.Create();
        var (_, bls) = await Types(s);
        await Require(s, bls);
        var timesheet = await s.FilledTimesheet();

        var error = await SubmitFails(s, timesheet.TimesheetId);

        Assert.Contains("BLS is not on file", Text(error));
    }

    [Fact]
    public async Task ARenewedCredential_LetsTheSubmitThrough()
    {
        using var s = await Scenario.Create();
        var (_, bls) = await Types(s);
        await Require(s, bls);
        var timesheet = await s.FilledTimesheet();
        await SubmitFails(s, timesheet.TimesheetId);

        s.Harness.SignInAs(s.ClinicianUser);
        await s.Harness.Get<ICredentialService>().Add(s.Clinician.Id, Held(bls, new LocalDate(2027, 1, 1)));
        await s.Submit(timesheet.TimesheetId);

        Assert.Equal(TimesheetStatusConstants.Submitted, (await s.Context.Timesheet.AsNoTracking().FirstAsync(x => x.Id == timesheet.TimesheetId)).Status);
    }

    [Fact]
    public async Task AWarnFacility_LetsTheSubmitThrough_AndTheTimesheetShowsTheGap()
    {
        using var s = await Scenario.Create();
        var (_, bls) = await Types(s);
        await Require(s, bls);
        var facility = await s.Context.Facility.FirstAsync(x => x.Id == s.Facility.Id);
        facility.CredentialGate = CredentialGateConstants.Warn;
        await s.Context.SaveChangesAsync();
        var timesheet = await s.FilledTimesheet();

        s.Harness.SignInAs(s.ClinicianUser);
        var before = await s.Harness.Get<ITimesheetService>().Get(timesheet.TimesheetId);
        Assert.Equal(CredentialGateConstants.Warn, before.CredentialGate);
        Assert.Equal("BLS", Assert.Single(before.CredentialIssues).CredentialType);

        await s.Submit(timesheet.TimesheetId);
        var after = await s.Harness.Get<ITimesheetService>().Get(timesheet.TimesheetId);
        Assert.Equal(TimesheetStatusConstants.Submitted, after.Status);
        Assert.Single(after.CredentialIssues);
    }

    [Fact]
    public async Task AnAssignmentRequirement_AddsToTheFacilitys()
    {
        using var s = await Scenario.Create();
        var (rn, bls) = await Types(s);
        await Require(s, bls);
        s.Harness.SignInAs(s.Admin);
        var service = s.Harness.Get<ICredentialService>();
        await service.Add(s.Clinician.Id, Held(bls, null));
        var saved = await service.SaveAssignmentRequirements(s.Assignment.Id, new SaveCredentialRequirementsModel { CredentialTypeIds = [rn] });
        Assert.Equal("RN licence", Assert.Single(saved.Required).Name);
        Assert.Equal("BLS", Assert.Single(saved.Inherited).Name);
        var timesheet = await s.FilledTimesheet();

        var error = await SubmitFails(s, timesheet.TimesheetId);
        Assert.Contains("RN licence is not on file", Text(error));
        Assert.DoesNotContain("BLS", Text(error));
    }

    [Fact]
    public async Task TheGate_IsSetOnTheFacility_AndOnlyWhenSent()
    {
        using var s = await Scenario.Create();
        var (_, bls) = await Types(s);
        s.Harness.SignInAs(s.Admin);
        var service = s.Harness.Get<ICredentialService>();

        var warned = await service.SaveFacilityRequirements(s.Facility.Id, new SaveCredentialRequirementsModel { CredentialTypeIds = [bls], CredentialGate = CredentialGateConstants.Warn });
        Assert.Equal(CredentialGateConstants.Warn, warned.CredentialGate);

        var unchanged = await service.SaveFacilityRequirements(s.Facility.Id, new SaveCredentialRequirementsModel { CredentialTypeIds = [bls] });
        Assert.Equal(CredentialGateConstants.Warn, unchanged.CredentialGate);

        await Assert.ThrowsAsync<RequestValidationException>(() => service.SaveFacilityRequirements(s.Facility.Id,
            new SaveCredentialRequirementsModel { CredentialGate = CredentialGateConstants.Unknown }));
        await Assert.ThrowsAsync<RequestValidationException>(() => service.SaveAssignmentRequirements(s.Assignment.Id,
            new SaveCredentialRequirementsModel { CredentialGate = CredentialGateConstants.Block }));
    }

    [Fact]
    public async Task AnInactiveType_IsNotRequiredAnyMore()
    {
        using var s = await Scenario.Create();
        var (_, bls) = await Types(s);
        await Require(s, bls);
        s.Harness.SignInAs(s.Admin);
        await s.Harness.Get<ICredentialService>().UpdateType(bls, new SaveCredentialTypeModel { Name = "BLS", IsActive = false });
        var timesheet = await s.FilledTimesheet();

        await s.Submit(timesheet.TimesheetId);
    }

    [Fact]
    public async Task StaffWithTheOverrideRight_ClearTheGate_WithAReasonOnTheHistory()
    {
        using var s = await Scenario.Create();
        var (_, bls) = await Types(s);
        await Require(s, bls);
        var timesheet = await s.FilledTimesheet();
        await SubmitFails(s, timesheet.TimesheetId);

        s.Harness.SignInAs(s.Admin);
        var gaps = await s.Harness.Get<ICredentialService>().OverrideGate(timesheet.TimesheetId, new SaveCredentialGateOverrideModel { Reason = "Renewal is in the mail; confirmed by phone." });
        Assert.Single(gaps);

        var evt = await s.Context.ApprovalEvent.SingleAsync(x => x.EventType == ApprovalEventTypeConstants.CredentialOverride);
        Assert.Equal("Admin", evt.ActorName);
        Assert.Contains("Renewal is in the mail", evt.Reason);
        Assert.Contains("BLS", evt.Reason);

        s.Harness.SignInAs(s.ClinicianUser);
        Assert.True((await s.Harness.Get<ITimesheetService>().Get(timesheet.TimesheetId)).CredentialGateOverridden);
        await s.Submit(timesheet.TimesheetId);
    }

    [Fact]
    public async Task TheOverride_IsForStaffWithTheRightOnly_AndNeedsAGap()
    {
        using var s = await Scenario.Create();
        var (_, bls) = await Types(s);
        var timesheet = await s.FilledTimesheet();
        var service = s.Harness.Get<ICredentialService>();
        var model = new SaveCredentialGateOverrideModel { Reason = "A good enough reason" };

        s.Harness.SignInAs(s.Billing);
        await Assert.ThrowsAsync<ForbiddenException>(() => service.OverrideGate(timesheet.TimesheetId, model));

        s.Harness.SignInAs(s.Admin);
        await Assert.ThrowsAsync<RequestValidationException>(() => service.OverrideGate(timesheet.TimesheetId, model));

        await Require(s, bls);
        await Assert.ThrowsAsync<RequestValidationException>(() => service.OverrideGate(timesheet.TimesheetId, new SaveCredentialGateOverrideModel { Reason = "no" }));
    }

    [Fact]
    public async Task OnlyAdminsAndAccountManagers_HoldTheOverrideRight()
    {
        var holders = Enum.GetValues<UserRoleConstants>().Where(r => Nullref.Timesheets.Infrastructure.RolePermissions.Has(r, PermissionConstants.CredentialOverride)).ToList();
        Assert.Equal([UserRoleConstants.Admin, UserRoleConstants.AccountManager], holders.Order());
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Requirements_NeedFacilityPermissions_AndKnownTypes()
    {
        using var s = await Scenario.Create();
        await Types(s);
        var service = s.Harness.Get<ICredentialService>();

        s.Harness.SignInAs(s.Approver);
        await Assert.ThrowsAsync<ForbiddenException>(() => service.SaveFacilityRequirements(s.Facility.Id, new SaveCredentialRequirementsModel()));

        s.Harness.SignInAs(s.Admin);
        await Assert.ThrowsAsync<RequestValidationException>(() => service.SaveFacilityRequirements(s.Facility.Id, new SaveCredentialRequirementsModel { CredentialTypeIds = [Guid.NewGuid()] }));
    }

    [Fact]
    public async Task TheExpiringList_HoldsWhatExpiresWithinTheWindow_AndWhatAlreadyHas()
    {
        using var s = await Scenario.Create();
        var (_, bls) = await Types(s);
        var service = s.Harness.Get<ICredentialService>();
        await service.Add(s.Clinician.Id, Held(bls, new LocalDate(2026, 10, 1)));   // expired
        await service.Add(s.Clinician.Id, Held(bls, new LocalDate(2026, 10, 30)));  // 16 days
        await service.Add(s.Clinician.Id, Held(bls, new LocalDate(2027, 6, 1)));    // far
        await service.Add(s.Clinician.Id, Held(bls, null));                          // never

        var list = (await service.ListExpiring(new CredentialExpiringQueryModel { Days = 30 })).Items;

        Assert.Equal([-13, 16], list.Select(x => x.DaysToExpiry!.Value));
        s.Harness.SignInAs(s.ClinicianUser);
        await Assert.ThrowsAsync<ForbiddenException>(() => service.ListExpiring(new CredentialExpiringQueryModel { Days = 30 }));
    }

    [Fact]
    public async Task TheExpiringList_IsPaged_WithTheCountOfTheWholeList()
    {
        using var s = await Scenario.Create();
        var (_, bls) = await Types(s);
        var service = s.Harness.Get<ICredentialService>();
        await service.Add(s.Clinician.Id, Held(bls, new LocalDate(2026, 10, 1)));
        await service.Add(s.Clinician.Id, Held(bls, new LocalDate(2026, 10, 30)));
        await service.Add(s.Clinician.Id, Held(bls, new LocalDate(2026, 11, 5)));

        var second = await service.ListExpiring(new CredentialExpiringQueryModel { Days = 60, PageNumber = 2, PageSize = 2 });

        Assert.Equal(3, second.TotalItems);
        Assert.Equal(2, second.TotalPages);
        Assert.Equal(2, second.PageNumber);
        Assert.Equal(22, Assert.Single(second.Items).DaysToExpiry);
        await Assert.ThrowsAsync<RequestValidationException>(() => service.ListExpiring(new CredentialExpiringQueryModel { Days = 400 }));
    }

    // ---- reminders ----

    private static CredentialExpiryJob Job(Scenario s) => ActivatorUtilities.CreateInstance<CredentialExpiryJob>(s.Harness.Get<IServiceProvider>());

    [Fact]
    public async Task TheExpiryJob_RemindsOncePerThreshold_AndTellsAccountManagers()
    {
        using var s = await Scenario.Create();
        var (_, bls) = await Types(s);
        var manager = new AppUser { Email = "am@example.com", DisplayName = "Alex Manager", Role = UserRoleConstants.AccountManager, IsActive = true, PasswordHash = "unused" };
        s.Context.AppUser.Add(manager);
        await s.Context.SaveChangesAsync();
        var service = s.Harness.Get<ICredentialService>();
        s.Harness.SignInAs(s.Admin);
        await service.Add(s.Clinician.Id, Held(bls, new LocalDate(2026, 11, 3)));  // 20 days: the 30-day reminder

        Assert.Equal(1, await Job(s).Remind());
        Assert.Equal(0, await Job(s).Remind());

        var messages = await s.Context.NotificationMessage.Where(x => x.Kind == NotificationKindConstants.CredentialExpiring).ToListAsync();
        Assert.Contains(messages, m => m.RecipientUserId == s.ClinicianUser.Id && m.Subject.Contains("BLS expires Nov 3, 2026"));
        Assert.Contains(messages, m => m.RecipientUserId == manager.Id && m.TextBody!.Contains("Casey Nurse: BLS"));
        Assert.DoesNotContain(messages, m => m.RecipientUserId == s.Billing.Id);
    }

    [Fact]
    public async Task TheExpiryJob_RemindsAgainAtASmallerThreshold_ButNotTwiceForTheSameOne()
    {
        using var s = await Scenario.Create();
        var (_, bls) = await Types(s);
        s.Harness.SignInAs(s.Admin);
        var added = await s.Harness.Get<ICredentialService>().Add(s.Clinician.Id, Held(bls, new LocalDate(2026, 11, 3)));
        await Job(s).Remind();

        var stored = await s.Context.ClinicianCredential.FirstAsync(x => x.Id == added.CredentialId);
        Assert.Equal("30", stored.RemindedAt);

        // The credential is now 6 days out (as if the job ran on 2026-10-28).
        stored.RemindedAt = "30,14";
        stored.ExpiresDate = new DateOnly(2026, 10, 20);
        await s.Context.SaveChangesAsync();
        Assert.Equal(1, await Job(s).Remind());
        Assert.Equal("30,14,7", (await s.Context.ClinicianCredential.AsNoTracking().FirstAsync(x => x.Id == added.CredentialId)).RemindedAt);
        Assert.Equal(0, await Job(s).Remind());
    }

    [Fact]
    public async Task ARenewal_ClearsWhatWasRemindedAbout()
    {
        using var s = await Scenario.Create();
        var (_, bls) = await Types(s);
        s.Harness.SignInAs(s.Admin);
        var service = s.Harness.Get<ICredentialService>();
        var added = await service.Add(s.Clinician.Id, Held(bls, new LocalDate(2026, 11, 3)));
        await Job(s).Remind();

        await service.Update(added.CredentialId, Held(bls, new LocalDate(2026, 11, 10)));

        Assert.Null((await s.Context.ClinicianCredential.AsNoTracking().FirstAsync(x => x.Id == added.CredentialId)).RemindedAt);
    }

    [Fact]
    public async Task TheExpiryJob_IgnoresCredentialsOfInactiveClinicians_AndOnesFarAway()
    {
        using var s = await Scenario.Create();
        var (_, bls) = await Types(s);
        s.Harness.SignInAs(s.Admin);
        var service = s.Harness.Get<ICredentialService>();
        await service.Add(s.Clinician.Id, Held(bls, new LocalDate(2027, 6, 1)));
        Assert.Equal(0, await Job(s).Remind());

        await service.Add(s.Clinician.Id, Held(bls, new LocalDate(2026, 10, 20)));
        var clinician = await s.Context.Clinician.FirstAsync(x => x.Id == s.Clinician.Id);
        clinician.IsActive = false;
        await s.Context.SaveChangesAsync();
        Assert.Equal(0, await Job(s).Remind());
    }
}
