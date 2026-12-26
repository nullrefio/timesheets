using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Correction.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Correction.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

public class InvoiceTests
{
    internal static SaveInvoicePaymentModel Payment(decimal amount, InvoicePaymentMethodConstants method = InvoicePaymentMethodConstants.Check, string? reference = null, LocalDate? date = null)
        => new() { Amount = amount, ReceivedDate = date ?? new LocalDate(2026, 10, 14), Method = method, Reference = reference };

    private static CreateInvoiceDraftModel Week(Scenario s, LocalDate? start = null, Guid? facility = null)
        => new() { FacilityId = facility ?? s.Facility.Id, PeriodStart = start ?? Scenario.Monday, PeriodEnd = (start ?? Scenario.Monday).PlusDays(6) };

    [Fact]
    public async Task Draft_TotalsTheApprovedWeek_AtTheBillRate()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        s.Harness.SignInAs(s.Billing);

        var draft = await s.Harness.Get<IInvoiceService>().CreateDraft(Week(s));

        Assert.Equal(InvoiceStatusConstants.Draft, draft.Status);
        Assert.Null(draft.InvoiceNumber);
        Assert.Equal(2600m, draft.Total); // 40 h x 65.00
        Assert.Equal(2600m, draft.Lines.Sum(x => x.Amount));
    }

    [Fact]
    public async Task Issue_AssignsTheNextNumber_LocksTheTimesheet_AndSetsTheDueDate()
    {
        using var s = await Scenario.Create();
        var id = await s.ApprovedWeek();
        s.Harness.SignInAs(s.Billing);
        var service = s.Harness.Get<IInvoiceService>();
        var draft = await service.CreateDraft(Week(s));

        var issued = await service.Issue(draft.InvoiceId, new IssueInvoiceModel());

        Assert.Equal("INV-2026-00001", issued.InvoiceNumber);
        Assert.Equal(InvoiceStatusConstants.Issued, issued.Status);
        Assert.Equal(new LocalDate(2026, 11, 13), issued.DueDate); // issued 2026-10-14 + 30 days
        var timesheet = await s.Context.Timesheet.AsNoTracking().SingleAsync(x => x.Id == id);
        Assert.Equal(TimesheetStatusConstants.Invoiced, timesheet.Status);
        Assert.Equal(draft.InvoiceId, timesheet.InvoiceId);
    }

    [Fact]
    public async Task DeletingADraft_NeverLeavesAGapInTheNumbers()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        await s.ApprovedWeek(weekStart: Scenario.Monday.PlusDays(7));
        s.Harness.SignInAs(s.Billing);
        var service = s.Harness.Get<IInvoiceService>();

        var throwaway = await service.CreateDraft(Week(s));
        await service.DeleteDraft(throwaway.InvoiceId);
        var first = await service.Issue((await service.CreateDraft(Week(s))).InvoiceId, new IssueInvoiceModel());
        var second = await service.Issue((await service.CreateDraft(Week(s, Scenario.Monday.PlusDays(7)))).InvoiceId, new IssueInvoiceModel());

        Assert.Equal("INV-2026-00001", first.InvoiceNumber);
        Assert.Equal("INV-2026-00002", second.InvoiceNumber);
    }

    [Fact]
    public async Task Issue_RefusesADraftBuiltBeforeAnotherTimesheetInThePeriodWasApproved()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        s.Harness.SignInAs(s.Billing);
        var service = s.Harness.Get<IInvoiceService>();
        var twoWeeks = new CreateInvoiceDraftModel { FacilityId = s.Facility.Id, PeriodStart = Scenario.Monday, PeriodEnd = Scenario.Monday.PlusDays(13) };
        var draft = await service.CreateDraft(twoWeeks);
        await s.ApprovedWeek(weekStart: Scenario.Monday.PlusDays(7));
        s.Harness.SignInAs(s.Billing);

        await Assert.ThrowsAsync<RequestValidationException>(() => service.Issue(draft.InvoiceId, new IssueInvoiceModel()));

        Assert.Equal(InvoiceStatusConstants.Draft, (await s.Context.Invoice.AsNoTracking().SingleAsync()).Status);
        Assert.Equal(2600m, draft.Total);
        var rebuilt = await service.Rebuild(draft.InvoiceId);
        Assert.Equal(5200m, rebuilt.Total);
        Assert.Equal(InvoiceStatusConstants.Issued, (await service.Issue(draft.InvoiceId, new IssueInvoiceModel())).Status);
    }

    [Fact]
    public async Task AnInvoicedTimesheet_IsNotBilledTwice()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        s.Harness.SignInAs(s.Billing);
        var service = s.Harness.Get<IInvoiceService>();
        await service.Issue((await service.CreateDraft(Week(s))).InvoiceId, new IssueInvoiceModel());

        await Assert.ThrowsAsync<RequestValidationException>(() => service.CreateDraft(Week(s)));
    }

    [Fact]
    public async Task Void_ReleasesTheTimesheet_AndKeepsTheNumberRetired()
    {
        using var s = await Scenario.Create();
        var id = await s.ApprovedWeek();
        s.Harness.SignInAs(s.Billing);
        var service = s.Harness.Get<IInvoiceService>();
        var issued = await service.Issue((await service.CreateDraft(Week(s))).InvoiceId, new IssueInvoiceModel());

        var voided = await service.Void(issued.InvoiceId, new VoidInvoiceModel { Reason = "Wrong facility contact" });

        Assert.Equal(InvoiceStatusConstants.Void, voided.Status);
        Assert.Equal("INV-2026-00001", voided.InvoiceNumber);
        var timesheet = await s.Context.Timesheet.AsNoTracking().SingleAsync(x => x.Id == id);
        Assert.Equal(TimesheetStatusConstants.Approved, timesheet.Status);
        Assert.Null(timesheet.InvoiceId);
        var next = await service.Issue((await service.CreateDraft(Week(s))).InvoiceId, new IssueInvoiceModel());
        Assert.Equal("INV-2026-00002", next.InvoiceNumber);
    }

    [Fact]
    public async Task RecordPayment_OnlyAfterIssue_AndPaidOnlyOnce()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        s.Harness.SignInAs(s.Billing);
        var service = s.Harness.Get<IInvoiceService>();
        var draft = await service.CreateDraft(Week(s));
        await Assert.ThrowsAnyAsync<Exception>(() => service.RecordPayment(draft.InvoiceId, Payment(10m)));
        var issued = await service.Issue(draft.InvoiceId, new IssueInvoiceModel());

        var paid = await service.RecordPayment(draft.InvoiceId, Payment(issued.Total));

        Assert.Equal(InvoiceStatusConstants.Paid, paid.Status);
        await Assert.ThrowsAnyAsync<Exception>(() => service.RecordPayment(draft.InvoiceId, Payment(1m)));
        await Assert.ThrowsAnyAsync<Exception>(() => service.Void(draft.InvoiceId, new VoidInvoiceModel { Reason = "x" }));
    }

    [Fact]
    public async Task ACorrectionAfterInvoicing_IsACreditOnTheNextInvoice_AndTheIssuedInvoiceIsUntouched()
    {
        using var s = await Scenario.Create();
        var id = await s.ApprovedWeek();
        s.Harness.SignInAs(s.Billing);
        var invoices = s.Harness.Get<IInvoiceService>();
        var first = await invoices.Issue((await invoices.CreateDraft(Week(s))).InvoiceId, new IssueInvoiceModel());
        var wednesday = (await s.Context.ShiftEntry.AsNoTracking().Where(x => x.TimesheetId == id).OrderBy(x => x.StartTimestamp).ToListAsync())[2];
        var start = Scenario.Monday.PlusDays(2).At(new LocalTime(8, 0));
        s.Harness.SignInAs(s.ClinicianUser);
        await s.Harness.Get<ICorrectionService>().Request(id, new RequestCorrectionModel
        {
            AdjustsEntryId = wednesday.Id,
            Start = start,
            End = start.PlusHours(6),
            UnpaidBreakMinutes = 0,
            ShiftType = ShiftTypeConstants.Regular,
            Reason = "Left early",
        });
        s.Harness.SignInAs(s.Approver);
        var correction = await s.Context.ShiftEntry.AsNoTracking().SingleAsync(x => x.AdjustsEntryId == wednesday.Id);
        await s.Harness.Get<ICorrectionService>().Approve(id, correction.Id);
        s.Harness.SignInAs(s.Billing);

        var next = await invoices.CreateDraft(Week(s, Scenario.Monday.PlusDays(7)));

        var credit = Assert.Single(next.Lines);
        Assert.Equal(InvoiceLineKindConstants.Adjustment, credit.Kind);
        Assert.Equal(-130m, credit.Amount); // 2 h x 65.00
        Assert.Equal(-120, credit.Minutes);
        var original = await invoices.Get(first.InvoiceId);
        Assert.Equal(2600m, original.Total);
    }

    [Fact]
    public async Task Approver_CannotSeeDraftInvoices_OrAnotherFacilitysInvoices()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        s.Harness.SignInAs(s.Billing);
        var service = s.Harness.Get<IInvoiceService>();
        var draft = await service.CreateDraft(Week(s));
        s.Harness.SignInAs(s.Approver);
        Assert.DoesNotContain((await service.List(new InvoiceQueryModel { PageSize = 100 })).Items, x => x.InvoiceId == draft.InvoiceId);
        s.Harness.SignInAs(s.Billing);
        await service.Issue(draft.InvoiceId, new IssueInvoiceModel());

        s.Harness.SignInAs(s.OtherApprover);

        Assert.Empty((await service.List(new InvoiceQueryModel { PageSize = 100 })).Items);
        await Assert.ThrowsAnyAsync<Exception>(() => service.Get(draft.InvoiceId));
    }

    [Fact]
    public async Task Clinician_CannotCreateInvoices()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.ClinicianUser);

        await Assert.ThrowsAsync<ForbiddenException>(() => s.Harness.Get<IInvoiceService>().CreateDraft(Week(s)));
    }
}

public class PayrollBatchTests
{
    private static CreatePayrollBatchModel Period(int weeks = 1)
        => new() { PeriodStart = Scenario.Monday, PeriodEnd = Scenario.Monday.PlusDays(7 * weeks - 1), PayDate = new LocalDate(2026, 10, 23) };

    [Fact]
    public async Task Draft_TotalsTheApprovedWeek_AtThePayRate()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        s.Harness.SignInAs(s.Payroll);

        var draft = await s.Harness.Get<IPayrollBatchService>().CreateDraft(Period());

        Assert.Equal(PayrollBatchStatusConstants.Draft, draft.Status);
        Assert.Equal(2000m, draft.TotalAmount); // 40 h x 50.00
        Assert.Equal(1, draft.ClinicianCount);
    }

    [Fact]
    public async Task Export_MarksTheTimesheet_ProducesTheCsv_AndTheWeekIsNotPaidTwice()
    {
        using var s = await Scenario.Create();
        var id = await s.ApprovedWeek();
        s.Harness.SignInAs(s.Payroll);
        var service = s.Harness.Get<IPayrollBatchService>();
        var draft = await service.CreateDraft(Period());

        var exported = await service.Export(draft.PayrollBatchId);
        var csv = await service.GetCsv(draft.PayrollBatchId);

        Assert.Equal(PayrollBatchStatusConstants.Exported, exported.Status);
        Assert.Equal(draft.PayrollBatchId, (await s.Context.Timesheet.AsNoTracking().SingleAsync(x => x.Id == id)).PayrollBatchId);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, csv.Content.Take(3).ToArray());
        var text = System.Text.Encoding.UTF8.GetString(csv.Content);
        Assert.Contains("\r\n", text);
        Assert.Contains("Casey Nurse", text);
        await Assert.ThrowsAsync<RequestValidationException>(() => service.CreateDraft(Period()));
    }

    [Fact]
    public async Task Export_RefusesADraftBuiltBeforeAnotherTimesheetInThePeriodWasApproved()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        s.Harness.SignInAs(s.Payroll);
        var service = s.Harness.Get<IPayrollBatchService>();
        var draft = await service.CreateDraft(Period(2));
        await s.ApprovedWeek(weekStart: Scenario.Monday.PlusDays(7));
        s.Harness.SignInAs(s.Payroll);

        await Assert.ThrowsAsync<RequestValidationException>(() => service.Export(draft.PayrollBatchId));

        Assert.Equal(PayrollBatchStatusConstants.Draft, (await s.Context.PayrollBatch.AsNoTracking().SingleAsync()).Status);
        Assert.Equal(2000m, draft.TotalAmount);
        Assert.Equal(4000m, (await service.Rebuild(draft.PayrollBatchId)).TotalAmount);
        Assert.Equal(PayrollBatchStatusConstants.Exported, (await service.Export(draft.PayrollBatchId)).Status);
    }

    [Fact]
    public async Task ACorrectionAfterExport_IsAnAdjustmentLineInTheNextBatch_AndAnExportedBatchCannotBeRebuilt()
    {
        using var s = await Scenario.Create();
        var id = await s.ApprovedWeek();
        s.Harness.SignInAs(s.Payroll);
        var payroll = s.Harness.Get<IPayrollBatchService>();
        var first = await payroll.CreateDraft(Period());
        await payroll.Export(first.PayrollBatchId);
        var tuesday = (await s.Context.ShiftEntry.AsNoTracking().Where(x => x.TimesheetId == id).OrderBy(x => x.StartTimestamp).ToListAsync())[1];
        var start = Scenario.Monday.PlusDays(1).At(new LocalTime(8, 0));
        s.Harness.SignInAs(s.ClinicianUser);
        await s.Harness.Get<ICorrectionService>().Request(id, new RequestCorrectionModel
        {
            AdjustsEntryId = tuesday.Id,
            Start = start,
            End = start.PlusHours(6),
            UnpaidBreakMinutes = 0,
            ShiftType = ShiftTypeConstants.Regular,
            Reason = "Left early",
        });
        s.Harness.SignInAs(s.Approver);
        var correction = await s.Context.ShiftEntry.AsNoTracking().SingleAsync(x => x.AdjustsEntryId == tuesday.Id);
        await s.Harness.Get<ICorrectionService>().Approve(id, correction.Id);
        s.Harness.SignInAs(s.Payroll);

        var next = await payroll.CreateDraft(new CreatePayrollBatchModel { PeriodStart = Scenario.Monday.PlusDays(7), PeriodEnd = Scenario.Monday.PlusDays(13) });

        var line = Assert.Single((await payroll.ListLines(next.PayrollBatchId, new PayrollBatchLineQueryModel())).Items);
        Assert.Equal(PayrollLineKindConstants.Adjustment, line.Kind);
        Assert.Equal(-100m, line.Amount); // 2 h x 50.00
        await Assert.ThrowsAnyAsync<Exception>(() => payroll.Rebuild(first.PayrollBatchId));
        await Assert.ThrowsAnyAsync<Exception>(() => payroll.DeleteDraft(first.PayrollBatchId));
    }

    [Fact]
    public async Task ApproverAndClinician_CannotUsePayroll()
    {
        using var s = await Scenario.Create();
        var service = s.Harness.Get<IPayrollBatchService>();

        s.Harness.SignInAs(s.Approver);
        await Assert.ThrowsAsync<ForbiddenException>(() => service.CreateDraft(Period()));
        s.Harness.SignInAs(s.ClinicianUser);
        await Assert.ThrowsAsync<ForbiddenException>(() => service.CreateDraft(Period()));
    }
}

public static class ExpenseSeed
{
    /// <summary>Adds a billable $118.00 lodging expense to a draft timesheet (before it is submitted).</summary>
    public static async Task Lodging(Scenario s, Guid timesheetId, bool billable = true)
    {
        s.Harness.SignInAs(s.ClinicianUser);
        var expenses = s.Harness.Get<IExpenseService>();
        var expense = await expenses.Add(timesheetId, new SaveExpenseModel
        {
            ExpenseType = ExpenseTypeConstants.Lodging,
            ExpenseDate = Scenario.Monday.PlusDays(1),
            Description = "Hotel, one night",
            Amount = 118m,
            IsBillable = billable,
        });

        // Over $75, so the timesheet cannot be submitted without a receipt.
        await expenses.AddReceipt(timesheetId, expense.ExpenseId, new AddReceiptModel { FileName = "hotel.png", ContentType = "image/png", Content = Png });
    }

    /// <summary>The eight-byte PNG signature and a little padding: enough for the file-type check.</summary>
    public static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];
}

public class ExpenseLineTests
{
    [Fact]
    public async Task InvoiceDraft_WithABillableExpense_SavesAnExpenseLineWithNoRateType()
    {
        using var s = await Scenario.Create();
        var timesheet = await s.FilledTimesheet();
        await ExpenseSeed.Lodging(s, timesheet.TimesheetId);
        await s.Submit(timesheet.TimesheetId);
        s.Harness.SignInAs(s.Approver);
        await s.Harness.Get<IApprovalService>().Approve(timesheet.TimesheetId, s.Approval);
        s.Harness.SignInAs(s.Billing);

        var draft = await s.Harness.Get<IInvoiceService>().CreateDraft(new CreateInvoiceDraftModel { FacilityId = s.Facility.Id, PeriodStart = Scenario.Monday, PeriodEnd = Scenario.Monday.PlusDays(6) });

        var expense = Assert.Single(draft.Lines, x => x.Kind == InvoiceLineKindConstants.Expense);
        Assert.Null(expense.RateType);
        Assert.Equal(118m, expense.Amount);
        Assert.Equal(2600m + 118m, draft.Total);
    }

    [Fact]
    public async Task PayrollDraft_WithAnExpense_ReimbursesItWithNoRateType()
    {
        using var s = await Scenario.Create();
        var timesheet = await s.FilledTimesheet();
        await ExpenseSeed.Lodging(s, timesheet.TimesheetId, billable: false);
        await s.Submit(timesheet.TimesheetId);
        s.Harness.SignInAs(s.Approver);
        await s.Harness.Get<IApprovalService>().Approve(timesheet.TimesheetId, s.Approval);
        s.Harness.SignInAs(s.Payroll);

        var payroll = s.Harness.Get<IPayrollBatchService>();
        var draft = await payroll.CreateDraft(new CreatePayrollBatchModel { PeriodStart = Scenario.Monday, PeriodEnd = Scenario.Monday.PlusDays(6) });

        var lines = (await payroll.ListLines(draft.PayrollBatchId, new PayrollBatchLineQueryModel())).Items;
        var line = Assert.Single(lines, x => x.Kind == PayrollLineKindConstants.Expense);
        Assert.Equal(118m, line.Amount);
        Assert.Equal(2000m + 118m, draft.TotalAmount);
    }

    [Fact]
    public async Task ANonBillableExpense_IsReimbursedButNeverInvoiced()
    {
        using var s = await Scenario.Create();
        var timesheet = await s.FilledTimesheet();
        await ExpenseSeed.Lodging(s, timesheet.TimesheetId, billable: false);
        await s.Submit(timesheet.TimesheetId);
        s.Harness.SignInAs(s.Approver);
        await s.Harness.Get<IApprovalService>().Approve(timesheet.TimesheetId, s.Approval);
        s.Harness.SignInAs(s.Billing);

        var draft = await s.Harness.Get<IInvoiceService>().CreateDraft(new CreateInvoiceDraftModel { FacilityId = s.Facility.Id, PeriodStart = Scenario.Monday, PeriodEnd = Scenario.Monday.PlusDays(6) });

        Assert.DoesNotContain(draft.Lines, x => x.Kind == InvoiceLineKindConstants.Expense);
        Assert.Equal(2600m, draft.Total);
    }
}
