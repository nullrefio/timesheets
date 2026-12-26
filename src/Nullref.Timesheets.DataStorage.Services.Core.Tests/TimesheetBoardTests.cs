using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>The extra fields the timesheets board reads from the list endpoint.</summary>
public class TimesheetBoardTests
{
    private static async Task<List<TimesheetListModel>> List(Scenario s, AppUser caller)
    {
        s.Harness.SignInAs(caller);
        return (await s.Harness.Get<ITimesheetService>().List(new TimesheetQueryModel { PageSize = 100 })).Items;
    }

    [Fact]
    public async Task ApprovedTimesheet_CarriesBillAmount_Overtime_WorkerType_AndTitle()
    {
        using var s = await Scenario.Create(OvertimeRuleConstants.Weekly40);
        await s.ApprovedWeek(days: 5, hours: 9); // 45 h: 40 regular at 65, 5 overtime at 97.50

        var item = Assert.Single(await List(s, s.Billing));

        Assert.Equal(2600m + 5 * 97.5m, item.BillAmount);
        Assert.Equal(300, item.OvertimeMinutes);
        Assert.Equal(1, item.SubmissionCount);
        Assert.Equal(WorkerTypeConstants.W2, item.WorkerType);
        Assert.Equal("Locum RN", item.AssignmentTitle);
    }

    [Fact]
    public async Task UnapprovedTimesheet_HasNoBillAmount()
    {
        using var s = await Scenario.Create();
        var sheet = await s.FilledTimesheet();
        await s.Submit(sheet.TimesheetId);

        var item = Assert.Single(await List(s, s.Billing));

        Assert.Null(item.BillAmount);
        Assert.Equal(0, item.OvertimeMinutes);
    }

    [Fact]
    public async Task ARejectedAndResubmittedTimesheet_CountsEverySubmission()
    {
        using var s = await Scenario.Create();
        var sheet = await s.FilledTimesheet();
        await s.Submit(sheet.TimesheetId);
        s.Harness.SignInAs(s.Approver);
        await s.Harness.Get<IApprovalService>().Reject(sheet.TimesheetId, new RejectModel { Reason = "Wrong dates" });
        await s.Submit(sheet.TimesheetId);

        var item = Assert.Single(await List(s, s.Admin));

        Assert.Equal(2, item.SubmissionCount);
    }

    [Fact]
    public async Task ARoleWithoutBillRateView_NeverSeesTheBillAmount()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();

        var item = Assert.Single(await List(s, s.ClinicianUser));

        Assert.Null(item.BillAmount);
    }
}
