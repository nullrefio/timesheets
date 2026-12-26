using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>The staff "remind approver" action on the timesheets board.</summary>
public class ApprovalReminderTests
{
    [Fact]
    public async Task Remind_RightAfterSubmit_IsRefused_BecauseTheApproverWasJustAsked()
    {
        using var s = await Scenario.Create();
        var id = (await s.FilledTimesheet()).TimesheetId;
        await s.Submit(id);
        var before = await s.Context.ApprovalLink.CountAsync(x => x.TimesheetId == id);
        s.Harness.SignInAs(s.Admin);

        await Assert.ThrowsAnyAsync<Exception>(() => s.Harness.Get<IApprovalService>().Remind(id));

        Assert.Equal(before, await s.Context.ApprovalLink.CountAsync(x => x.TimesheetId == id));
    }

    [Fact]
    public async Task Remind_AfterTheLastLinkAged_IssuesAFreshLink()
    {
        using var s = await Scenario.Create();
        var id = (await s.FilledTimesheet()).TimesheetId;
        await s.Submit(id);
        foreach (var link in await s.Context.ApprovalLink.Where(x => x.TimesheetId == id).ToListAsync())
            link.ExpiresTimestamp = link.ExpiresTimestamp.AddDays(-3);
        await s.Context.SaveChangesAsync();
        var before = await s.Context.ApprovalLink.CountAsync(x => x.TimesheetId == id);
        s.Harness.SignInAs(s.Admin);

        var result = await s.Harness.Get<IApprovalService>().Remind(id);

        Assert.Equal(id, result.TimesheetId);
        Assert.True(await s.Context.ApprovalLink.CountAsync(x => x.TimesheetId == id) > before);
    }

    [Fact]
    public async Task Remind_ATimesheetThatIsNotWaiting_IsRefused()
    {
        using var s = await Scenario.Create();
        var id = await s.ApprovedWeek();
        s.Harness.SignInAs(s.Admin);

        await Assert.ThrowsAnyAsync<Exception>(() => s.Harness.Get<IApprovalService>().Remind(id));
    }

    [Fact]
    public async Task Remind_ByAnApprover_IsRefused()
    {
        using var s = await Scenario.Create();
        var id = (await s.FilledTimesheet()).TimesheetId;
        await s.Submit(id);
        s.Harness.SignInAs(s.Approver);

        await Assert.ThrowsAnyAsync<Exception>(() => s.Harness.Get<IApprovalService>().Remind(id));
    }
}
