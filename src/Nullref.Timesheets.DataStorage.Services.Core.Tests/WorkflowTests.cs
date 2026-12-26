using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

public class TimesheetWorkflowTests
{
    [Fact]
    public async Task Submit_ThenApprove_ByTheFacilitysApprover_MarksTheTimesheetApproved()
    {
        // Arrange
        using var s = await Scenario.Create();
        var id = await s.ApprovedWeek();

        // Act
        var saved = await s.Context.Timesheet.AsNoTracking().SingleAsync(x => x.Id == id);

        // Assert
        Assert.Equal(TimesheetStatusConstants.Approved, saved.Status);
        Assert.NotNull(saved.ApprovedTimestamp);
    }

    [Fact]
    public async Task AddEntry_ToAnApprovedTimesheet_IsRefused()
    {
        using var s = await Scenario.Create();
        var id = await s.ApprovedWeek();
        s.Harness.SignInAs(s.ClinicianUser);
        var start = Scenario.Monday.PlusDays(5).At(new LocalTime(8, 0));

        await Assert.ThrowsAnyAsync<Exception>(() =>
            s.Harness.Get<IShiftEntryService>().Add(id, new SaveShiftEntryModel { Start = start, End = start.PlusHours(4), ShiftType = ShiftTypeConstants.Regular }));

        Assert.Equal(5, await s.Context.ShiftEntry.CountAsync(x => x.TimesheetId == id));
    }

    [Fact]
    public async Task UpdateAndDeleteEntry_OnAnApprovedTimesheet_AreRefused()
    {
        using var s = await Scenario.Create();
        var id = await s.ApprovedWeek();
        var entry = await s.Context.ShiftEntry.AsNoTracking().FirstAsync(x => x.TimesheetId == id);
        s.Harness.SignInAs(s.ClinicianUser);
        var entries = s.Harness.Get<IShiftEntryService>();
        var start = Scenario.Monday.At(new LocalTime(9, 0));

        await Assert.ThrowsAnyAsync<Exception>(() => entries.Update(id, entry.Id, new SaveShiftEntryModel { Start = start, End = start.PlusHours(2), ShiftType = ShiftTypeConstants.Regular }));
        await Assert.ThrowsAnyAsync<Exception>(() => entries.Delete(id, entry.Id));

        Assert.Equal(entry.EndTimestamp, (await s.Context.ShiftEntry.AsNoTracking().SingleAsync(x => x.Id == entry.Id)).EndTimestamp);
    }

    [Fact]
    public async Task Submit_WithNoEntries_IsRefused()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.ClinicianUser);
        var timesheet = await s.Harness.Get<ITimesheetService>().Open(new OpenTimesheetModel { AssignmentId = s.Assignment.Id, Date = Scenario.Monday });

        await Assert.ThrowsAnyAsync<Exception>(() => s.Harness.Get<ITimesheetService>().Submit(timesheet.TimesheetId, s.Sign));

        Assert.Equal(TimesheetStatusConstants.Draft, (await s.Context.Timesheet.AsNoTracking().SingleAsync(x => x.Id == timesheet.TimesheetId)).Status);
    }

    [Fact]
    public async Task Approve_ByAnApproverOfAnotherFacility_IsRefused_AndChangesNothing()
    {
        using var s = await Scenario.Create();
        var timesheet = await s.FilledTimesheet();
        await s.Submit(timesheet.TimesheetId);
        s.Harness.SignInAs(s.OtherApprover);

        await Assert.ThrowsAnyAsync<Exception>(() => s.Harness.Get<IApprovalService>().Approve(timesheet.TimesheetId, s.Approval));

        Assert.Equal(TimesheetStatusConstants.Submitted, (await s.Context.Timesheet.AsNoTracking().SingleAsync(x => x.Id == timesheet.TimesheetId)).Status);
    }

    [Fact]
    public async Task Approver_CannotSeeAnotherFacilitysTimesheet_InTheList_OrByIdentifier()
    {
        using var s = await Scenario.Create();
        var timesheet = await s.FilledTimesheet();
        await s.Submit(timesheet.TimesheetId);
        s.Harness.SignInAs(s.OtherApprover);
        var service = s.Harness.Get<ITimesheetService>();

        var list = (await service.List(new TimesheetQueryModel { PageSize = 100 })).Items;

        Assert.DoesNotContain(list, x => x.TimesheetId == timesheet.TimesheetId);
        await Assert.ThrowsAnyAsync<Exception>(() => service.Get(timesheet.TimesheetId));
    }

    [Fact]
    public async Task Clinician_CannotApproveTheirOwnTimesheet()
    {
        using var s = await Scenario.Create();
        var timesheet = await s.FilledTimesheet();
        await s.Submit(timesheet.TimesheetId);

        await Assert.ThrowsAnyAsync<Exception>(() => s.Harness.Get<IApprovalService>().Approve(timesheet.TimesheetId, s.Approval));
    }

    [Fact]
    public async Task Reject_ReturnsTheTimesheetToTheClinicianForEditing()
    {
        using var s = await Scenario.Create();
        var timesheet = await s.FilledTimesheet();
        await s.Submit(timesheet.TimesheetId);
        s.Harness.SignInAs(s.Approver);

        await s.Harness.Get<IApprovalService>().Reject(timesheet.TimesheetId, new RejectModel { Reason = "Tuesday is wrong" });

        var saved = await s.Context.Timesheet.AsNoTracking().SingleAsync(x => x.Id == timesheet.TimesheetId);
        Assert.Equal(TimesheetStatusConstants.Rejected, saved.Status);
        s.Harness.SignInAs(s.ClinicianUser);
        var start = Scenario.Monday.PlusDays(5).At(new LocalTime(8, 0));
        await s.Harness.Get<IShiftEntryService>().Add(timesheet.TimesheetId, new SaveShiftEntryModel { Start = start, End = start.PlusHours(2), ShiftType = ShiftTypeConstants.Regular });
    }

    [Fact]
    public async Task Clinician_CannotOpenOrReadAnotherClinciansTimesheet()
    {
        using var s = await Scenario.Create();
        var timesheet = await s.FilledTimesheet();
        var other = new AppUser { Email = "other@example.com", DisplayName = "Other", Role = UserRoleConstants.Clinician, IsActive = true, PasswordHash = "x" };
        s.Context.AppUser.Add(other);
        s.Context.Clinician.Add(new Clinician { AppUserId = other.Id, FirstName = "O", LastName = "Ther" });
        await s.Context.SaveChangesAsync();
        s.Harness.SignInAs(other);

        await Assert.ThrowsAnyAsync<Exception>(() => s.Harness.Get<ITimesheetService>().Get(timesheet.TimesheetId));
        await Assert.ThrowsAnyAsync<Exception>(() => s.Harness.Get<ITimesheetService>().Open(new OpenTimesheetModel { AssignmentId = s.Assignment.Id, Date = Scenario.Monday }));
    }
}

public class ApprovalLinkTests
{
    private static async Task<(Scenario Scenario, Guid TimesheetId, string Token)> Submitted()
    {
        var s = await Scenario.Create();
        var timesheet = await s.FilledTimesheet();
        await s.Submit(timesheet.TimesheetId);
        var token = SecureToken.Generate();
        s.Context.ApprovalLink.Add(new ApprovalLink
        {
            TimesheetId = timesheet.TimesheetId,
            ApproverUserId = s.Approver.Id,
            TokenHash = SecureToken.Hash(token),
            ExpiresTimestamp = ServiceHarness.Now.AddDays(7),
        });
        await s.Context.SaveChangesAsync();
        s.Harness.SignOut();
        return (s, timesheet.TimesheetId, token);
    }

    [Fact]
    public async Task Approve_WithAValidToken_Works_AndTheTokenWorksOnlyOnce()
    {
        var (s, id, token) = await Submitted();
        using var _ = s;
        var links = s.Harness.Get<IApprovalLinkService>();

        await links.Approve(token, s.Approval);
        var again = await Assert.ThrowsAnyAsync<Exception>(() => links.Approve(token, s.Approval));

        Assert.IsType<EntityNotFoundException>(again); // unknown, used and expired tokens are indistinguishable to the caller
        Assert.Equal(TimesheetStatusConstants.Approved, (await s.Context.Timesheet.AsNoTracking().SingleAsync(x => x.Id == id)).Status);
    }

    [Fact]
    public async Task Approve_WithAnExpiredToken_IsRefused()
    {
        var (s, id, token) = await Submitted();
        using var _ = s;
        var link = await s.Context.ApprovalLink.SingleAsync(x => x.TokenHash == SecureToken.Hash(token));
        link.ExpiresTimestamp = ServiceHarness.Now.AddMinutes(-1);
        await s.Context.SaveChangesAsync();

        await Assert.ThrowsAsync<EntityNotFoundException>(() => s.Harness.Get<IApprovalLinkService>().Approve(token, s.Approval));

        Assert.Equal(TimesheetStatusConstants.Submitted, (await s.Context.Timesheet.AsNoTracking().SingleAsync(x => x.Id == id)).Status);
    }

    [Fact]
    public async Task Approve_WithAGuessedToken_IsRefused()
    {
        var (s, _, _) = await Submitted();
        using var _ = s;

        await Assert.ThrowsAsync<EntityNotFoundException>(() => s.Harness.Get<IApprovalLinkService>().Approve(SecureToken.Generate(), s.Approval));
    }

    [Fact]
    public async Task Reject_WithAValidToken_ConsumesIt()
    {
        var (s, id, token) = await Submitted();
        using var _ = s;
        var links = s.Harness.Get<IApprovalLinkService>();

        await links.Reject(token, new RejectModel { Reason = "Hours are wrong" });

        Assert.Equal(TimesheetStatusConstants.Rejected, (await s.Context.Timesheet.AsNoTracking().SingleAsync(x => x.Id == id)).Status);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => links.Approve(token, s.Approval));
    }

    [Fact]
    public async Task TheTokenIsStoredOnlyAsAHash()
    {
        var (s, _, token) = await Submitted();
        using var _ = s;

        var hashes = await s.Context.ApprovalLink.AsNoTracking().Select(x => x.TokenHash).ToListAsync();

        Assert.DoesNotContain(token, hashes);
        Assert.Contains(SecureToken.Hash(token), hashes);
    }
}
