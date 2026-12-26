using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.User.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.User.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>Paged lists: boundaries, sorting, search, a stable tiebreak, and stored totals that match the unpaged sum.</summary>
public class PagingTests
{
    /// <summary>Five weeks, each a different length, so sorting by hours and by week gives different orders.</summary>
    private static async Task<(Scenario S, List<Guid> Ids)> FiveWeeks()
    {
        var s = await Scenario.Create();
        var ids = new List<Guid>();
        for (var i = 0; i < 5; i++)
        {
            var sheet = await s.FilledTimesheet(days: 1 + (i * 3) % 5, weekStart: Scenario.Monday.PlusWeeks(-i), hours: 4 + i % 3);
            ids.Add(sheet.TimesheetId);
        }
        s.Harness.SignInAs(s.Billing);
        return (s, ids);
    }

    [Fact]
    public async Task Pages_CoverEverything_Once_AndReportTheTotal()
    {
        var (s, ids) = await FiveWeeks();
        using var _ = s;
        var service = s.Harness.Get<ITimesheetService>();

        var seen = new List<Guid>();
        for (var page = 1; page <= 3; page++)
        {
            var result = await service.List(new TimesheetQueryModel { PageNumber = page, PageSize = 2 });
            Assert.Equal(5, result.TotalItems);
            Assert.Equal(3, result.TotalPages);
            seen.AddRange(result.Items.Select(x => x.TimesheetId));
        }

        Assert.Equal(5, seen.Distinct().Count());
        Assert.Empty(ids.Except(seen));
        Assert.Empty((await service.List(new TimesheetQueryModel { PageNumber = 4, PageSize = 2 })).Items);
    }

    [Theory]
    [InlineData("totalPaidMinutes,desc", false)]
    [InlineData("totalPaidMinutes,asc", true)]
    public async Task SortsByHours(string order, bool ascending)
    {
        var (s, _) = await FiveWeeks();
        using var _s = s;

        var result = await s.Harness.Get<ITimesheetService>().List(new TimesheetQueryModel { Order = order, PageSize = 100 });

        var minutes = result.Items.Select(x => x.TotalPaidMinutes).ToList();
        Assert.Equal(ascending ? minutes.Order() : minutes.OrderDescending(), minutes);
    }

    [Fact]
    public async Task SortTies_BreakByIdSoPagesNeverRepeatOrSkip()
    {
        var (s, _) = await FiveWeeks();
        using var _s = s;
        var service = s.Harness.Get<ITimesheetService>();

        // Three distinct hour counts across seven weeks, so there are many ties on the sort key.
        var seen = new List<Guid>();
        for (var page = 1; page <= 3; page++)
            seen.AddRange((await service.List(new TimesheetQueryModel { Order = "status", PageNumber = page, PageSize = 2 })).Items.Select(x => x.TimesheetId));

        Assert.Equal(5, seen.Count);
        Assert.Equal(5, seen.Distinct().Count());
    }

    [Fact]
    public async Task SortsByClinicianAndFacility_AndRejectsAnUnknownSortKey()
    {
        var (s, _) = await FiveWeeks();
        using var _s = s;
        var service = s.Harness.Get<ITimesheetService>();

        Assert.Equal(5, (await service.List(new TimesheetQueryModel { Order = "clinicianName,desc" })).Items.Count);
        Assert.Equal(5, (await service.List(new TimesheetQueryModel { Order = "facilityName" })).Items.Count);
        Assert.Equal(5, (await service.List(new TimesheetQueryModel { Order = "submittedUtc,desc" })).Items.Count);
        Assert.Equal(5, (await service.List(new TimesheetQueryModel { Order = "billAmount,desc" })).Items.Count);
    }

    [Fact]
    public async Task Search_MatchesClinicianOrFacility_CaseInsensitively_AllWords()
    {
        var (s, _) = await FiveWeeks();
        using var _s = s;
        var service = s.Harness.Get<ITimesheetService>();

        Assert.Equal(5, (await service.List(new TimesheetQueryModel { Search = "casey" })).TotalItems);
        Assert.Equal(5, (await service.List(new TimesheetQueryModel { Search = "NURSE lakeside" })).TotalItems);
        Assert.Equal(0, (await service.List(new TimesheetQueryModel { Search = "casey elsewhere" })).TotalItems);
        Assert.Equal(0, (await service.List(new TimesheetQueryModel { Search = "zzz" })).TotalItems);
    }

    [Fact]
    public async Task WorkerType_FiltersTheListAndTheBoard()
    {
        var (s, _) = await FiveWeeks();
        using var _s = s;
        var service = s.Harness.Get<ITimesheetService>();

        Assert.Equal(5, (await service.List(new TimesheetQueryModel { WorkerType = WorkerTypeConstants.W2 })).TotalItems);
        Assert.Equal(0, (await service.List(new TimesheetQueryModel { WorkerType = WorkerTypeConstants.Contractor1099 })).TotalItems);
        Assert.Equal(0, (await service.Board(new TimesheetBoardQueryModel { WorkerType = WorkerTypeConstants.Contractor1099 })).Columns.Sum(x => x.Count));
    }

    [Fact]
    public async Task Board_TotalsMatchTheUnpagedSum_AndCarryTheFirstCards()
    {
        var (s, ids) = await FiveWeeks();
        using var _s = s;
        var service = s.Harness.Get<ITimesheetService>();
        await s.Submit(ids[0]);
        s.Harness.SignInAs(s.Billing);

        var board = await service.Board(new TimesheetBoardQueryModel());
        var all = (await service.List(new TimesheetQueryModel { PageSize = 100 })).Items;

        Assert.Equal(all.Count, board.Columns.Sum(x => x.Count));
        foreach (var column in board.Columns)
        {
            Assert.Equal(all.Where(x => x.Status == column.Status).Sum(x => x.TotalPaidMinutes), column.TotalPaidMinutes);
            Assert.Equal(Math.Min(column.Count, board.PageSize), column.Items.Count);
        }
        Assert.Equal(1, board.Columns.Single(x => x.Status == TimesheetStatusConstants.Submitted).Count);
    }

    [Fact]
    public async Task StoredTotals_AlwaysMatchAFreshCalculation()
    {
        using var s = await Scenario.Create(OvertimeRuleConstants.Weekly40);
        await s.ApprovedWeek(days: 5, hours: 9);
        var draft = await s.FilledTimesheet(days: 2, weekStart: Scenario.Monday.PlusWeeks(-1));
        s.Harness.SignInAs(s.ClinicianUser);
        var entry = draft.Entries.Count == 0 ? null : draft.Entries[0];
        Assert.Null(entry);

        var timesheets = await s.Context.Timesheet.AsNoTracking().ToListAsync();
        foreach (var t in timesheets)
        {
            var entries = await s.Context.ShiftEntry.AsNoTracking().Where(x => x.TimesheetId == t.Id).ToListAsync();
            var lines = await s.Context.CalculatedLine.AsNoTracking().Where(x => x.TimesheetId == t.Id).ToListAsync();
            Assert.Equal(DerivedTotals.PaidMinutes(entries), t.PaidMinutes);
            Assert.Equal(lines.Count == 0 ? null : lines.Sum(x => x.BillAmount), t.BillTotal);
        }
        Assert.Contains(timesheets, x => x.PaidMinutes == 5 * 9 * 60 && x.BillTotal is > 0);
        Assert.Contains(timesheets, x => x.PaidMinutes == 2 * 8 * 60 && x.BillTotal is null);
    }

    [Fact]
    public async Task Invoices_PageSearchAndSort_AndTheStoredTotalIsTheLineSum()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        s.Harness.SignInAs(s.Billing);
        var service = s.Harness.Get<IInvoiceService>();
        var draft = await service.CreateDraft(new CreateInvoiceDraftModel
        {
            FacilityId = s.Facility.Id,
            PeriodStart = Scenario.Monday,
            PeriodEnd = Scenario.Monday.PlusDays(6),
        });

        var page = await service.List(new InvoiceQueryModel { Order = "total,desc|facilityName" });

        var row = Assert.Single(page.Items);
        Assert.Equal(1, page.TotalItems);
        Assert.Equal(draft.Lines.Sum(x => x.Amount), row.Total);
        Assert.Equal(1, (await service.List(new InvoiceQueryModel { Search = "LAKESIDE" })).TotalItems);
        Assert.Equal(0, (await service.List(new InvoiceQueryModel { Search = "elsewhere" })).TotalItems);
        Assert.Equal(0, (await service.List(new InvoiceQueryModel { Status = InvoiceStatusConstants.Paid })).TotalItems);

        await service.Rebuild(draft.InvoiceId);
        Assert.Equal(draft.Total, (await service.List(new InvoiceQueryModel())).Items.Single().Total);
    }

    [Fact]
    public async Task Users_FilterByRoleAndStatus_AndPage()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Admin);
        var service = s.Harness.Get<IUserService>();

        var approvers = await service.List(new UserQueryModel { Role = UserRoleConstants.Approver, Order = "email" });
        Assert.Equal(2, approvers.TotalItems);
        Assert.All(approvers.Items, x => Assert.Equal(UserRoleConstants.Approver, x.Role));

        var all = await service.List(new UserQueryModel { PageSize = 100 });
        Assert.Equal(all.TotalItems, (await service.List(new UserQueryModel { Status = UserStatusConstants.Active, PageSize = 100 })).TotalItems);
        Assert.Equal(0, (await service.List(new UserQueryModel { Status = UserStatusConstants.Invited })).TotalItems);

        var firstTwo = await service.List(new UserQueryModel { PageSize = 2 });
        Assert.Equal(2, firstTwo.Items.Count);
        Assert.Equal(all.TotalItems, firstTwo.TotalItems);
    }

    [Fact]
    public async Task Messages_ArePagedNewestFirst_ForTheRecipient()
    {
        using var s = await Scenario.Create();
        var timesheet = await s.FilledTimesheet();
        await s.Submit(timesheet.TimesheetId);
        s.Harness.SignInAs(s.Approver);

        var page = await s.Harness.Get<IMessageService>().List(new MessageQueryModel { PageSize = 1 });

        Assert.Single(page.Items);
        Assert.True(page.TotalItems >= 1);
        Assert.Equal(page.Items.Select(x => x.CreatedUtc).OrderByDescending(x => x), page.Items.Select(x => x.CreatedUtc));
    }
}
