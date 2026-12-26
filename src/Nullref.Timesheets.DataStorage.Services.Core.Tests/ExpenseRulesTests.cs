using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ExpenseCorrection.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ExpenseCorrection.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ExpenseRule.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ExpenseRule.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.MileageRate.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.MileageRate.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>Mileage rates, the pay/bill split, facility limits and receipts (Step 32).</summary>
public class ExpensePricingTests
{
    private static SaveExpenseModel Mileage(decimal miles, int dayOffset = 1)
        => new() { ExpenseType = ExpenseTypeConstants.Mileage, ExpenseDate = Scenario.Monday.PlusDays(dayOffset), Description = "Housing to facility", Miles = miles, FromText = "Housing", ToText = "Lakeside", IsBillable = true };

    private static SaveExpenseModel Money(ExpenseTypeConstants type, decimal amount, int dayOffset = 1, bool billable = true)
        => new() { ExpenseType = type, ExpenseDate = Scenario.Monday.PlusDays(dayOffset), Description = $"{type} item", Amount = amount, IsBillable = billable };

    private static async Task<Guid> Draft(Scenario s)
    {
        s.Harness.SignInAs(s.ClinicianUser);
        return (await s.FilledTimesheet()).TimesheetId;
    }

    [Fact]
    public void TheBuiltInSchedule_ChangesOnTheFirstOfJanuary()
    {
        Assert.Equal(70.0m, MileageRates.IrsCents(new DateOnly(2025, 12, 31)));
        Assert.Equal(72.5m, MileageRates.IrsCents(new DateOnly(2026, 1, 1)));
        Assert.Equal(67.0m, MileageRates.IrsCents(new DateOnly(2023, 6, 1)));
    }

    [Fact]
    public async Task ARateChange_AppliesFromItsDate_NotToEarlierExpenses()
    {
        using var s = await Scenario.Create();
        s.Context.MileageRate.AddRange(
            new MileageRate { Scope = MileageRateScopeConstants.Default, EffectiveFrom = new DateOnly(2025, 1, 1), CentsPerMile = 70.0m },
            new MileageRate { Scope = MileageRateScopeConstants.Default, EffectiveFrom = new DateOnly(2026, 1, 1), CentsPerMile = 72.5m });
        await s.Context.SaveChangesAsync();

        var last = await MileageRates.Resolve(s.Context, s.Assignment.Id, s.Facility.Id, new DateOnly(2025, 12, 31));
        var first = await MileageRates.Resolve(s.Context, s.Assignment.Id, s.Facility.Id, new DateOnly(2026, 1, 1));

        Assert.Equal(0.70m, last.PayPerMile);
        Assert.Equal(0.725m, first.PayPerMile);
        Assert.Equal(70.00m, MileageRates.Amount(100m, last.PayPerMile));
        Assert.Equal(72.50m, MileageRates.Amount(100m, first.PayPerMile));
    }

    [Fact]
    public async Task Mileage_IsMilesTimesTheRate_RoundedHalfAwayFromZero_AndTheClientCannotSetTheAmount()
    {
        using var s = await Scenario.Create();
        var id = await Draft(s);
        var expenses = s.Harness.Get<IExpenseService>();

        var saved = await expenses.Add(id, Mileage(142m)); // 142 x 0.725 = 102.95

        Assert.Equal(102.95m, saved.Amount);
        Assert.Equal(0.725m, saved.RatePerMile);
        Assert.Equal("Housing", saved.FromText);

        var odd = await expenses.Add(id, Mileage(10.1m, 2)); // 10.1 x 0.725 = 7.3225 -> 7.32
        Assert.Equal(7.32m, odd.Amount);

        var withAmount = Mileage(10m);
        withAmount.Amount = 50m;
        await Assert.ThrowsAsync<RequestValidationException>(() => expenses.Add(id, withAmount));
    }

    [Fact]
    public async Task TheMileageQuote_IsThePayRateForThatDate_AndMustFallInTheWeek()
    {
        using var s = await Scenario.Create();
        var id = await Draft(s);
        var expenses = s.Harness.Get<IExpenseService>();

        var quote = await expenses.MileageQuote(id, Scenario.Monday.PlusDays(2));

        Assert.Equal(0.725m, quote.RatePerMile);
        await Assert.ThrowsAsync<RequestValidationException>(() => expenses.MileageQuote(id, Scenario.Monday.PlusDays(9)));
    }

    [Fact]
    public async Task APayOverrideOnTheAssignment_AndABillOverrideOnTheFacility_PriceTheTwoSidesSeparately()
    {
        using var s = await Scenario.Create();
        s.Context.MileageRate.AddRange(
            new MileageRate { Scope = MileageRateScopeConstants.Assignment, AssignmentId = s.Assignment.Id, EffectiveFrom = new DateOnly(2026, 1, 1), CentsPerMile = 60m },
            new MileageRate { Scope = MileageRateScopeConstants.Facility, FacilityId = s.Facility.Id, EffectiveFrom = new DateOnly(2026, 1, 1), CentsPerMile = 80m });
        await s.Context.SaveChangesAsync();
        var id = await Draft(s);

        var saved = await s.Harness.Get<IExpenseService>().Add(id, Mileage(100m));

        Assert.Equal(60.00m, saved.Amount);
        var stored = await s.Context.Expense.AsNoTracking().SingleAsync(x => x.Id == saved.ExpenseId);
        Assert.Equal(80.00m, stored.BillAmount);
        Assert.Null(saved.BillAmount); // a clinician never sees the bill side
    }

    [Fact]
    public async Task AFacilityMarkup_RaisesWhatIsBilled_NotWhatIsPaid()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Admin);
        await s.Harness.Get<IExpenseRuleService>().Save(s.Facility.Id, new SaveExpenseRulesModel { ExpenseMarkupPercent = 10m });
        var id = await Draft(s);

        var saved = await s.Harness.Get<IExpenseService>().Add(id, Money(ExpenseTypeConstants.Meals, 40m));

        Assert.Equal(40m, saved.Amount);
        Assert.Equal(44m, (await s.Context.Expense.AsNoTracking().SingleAsync(x => x.Id == saved.ExpenseId)).BillAmount);
    }

    [Fact]
    public async Task APerItemCap_RefusesAnExpenseOverIt_WithAMessageThatNamesTheLimit()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Admin);
        await s.Harness.Get<IExpenseRuleService>().Save(s.Facility.Id, new SaveExpenseRulesModel
        {
            Policies = [new SaveExpensePolicyModel { ExpenseType = ExpenseTypeConstants.Lodging, MaxPerItem = 150m }],
        });
        var id = await Draft(s);

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => s.Harness.Get<IExpenseService>().Add(id, Money(ExpenseTypeConstants.Lodging, 210m)));

        Assert.Contains("$150.00 per item at Lakeside", ex.Errors["Amount"].Single().Message);
        Assert.Contains("$210.00", ex.Errors["Amount"].Single().Message);
        await s.Harness.Get<IExpenseService>().Add(id, Money(ExpenseTypeConstants.Lodging, 150m)); // at the cap is fine
    }

    [Fact]
    public async Task APerDayCap_CountsWhatIsAlreadyClaimedThatDay_AndAnEditDoesNotCountItselfTwice()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Admin);
        await s.Harness.Get<IExpenseRuleService>().Save(s.Facility.Id, new SaveExpenseRulesModel
        {
            Policies = [new SaveExpensePolicyModel { ExpenseType = ExpenseTypeConstants.Meals, MaxPerDay = 60m }],
        });
        var id = await Draft(s);
        var expenses = s.Harness.Get<IExpenseService>();
        var breakfast = await expenses.Add(id, Money(ExpenseTypeConstants.Meals, 35m));

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => expenses.Add(id, Money(ExpenseTypeConstants.Meals, 30m)));
        Assert.Contains("per day", ex.Errors["Amount"].Single().Message);
        Assert.Contains("$35.00 is already claimed", ex.Errors["Amount"].Single().Message);

        await expenses.Add(id, Money(ExpenseTypeConstants.Meals, 30m, dayOffset: 2)); // another day
        await expenses.Update(id, breakfast.ExpenseId, Money(ExpenseTypeConstants.Meals, 60m)); // the edited row is replaced, not added
    }

    [Fact]
    public async Task AnExpenseOverTheReceiptThreshold_BlocksSubmit_UntilAReceiptIsAttached_AndMileageNeverNeedsOne()
    {
        using var s = await Scenario.Create();
        var id = await Draft(s);
        var expenses = s.Harness.Get<IExpenseService>();
        await expenses.Add(id, Mileage(300m));
        await expenses.Add(id, Money(ExpenseTypeConstants.Meals, 75m, 2)); // at the threshold: no receipt needed
        var hotel = await expenses.Add(id, Money(ExpenseTypeConstants.Lodging, 118m));

        Assert.True(hotel.NeedsReceipt);
        Assert.Equal(75m, hotel.ReceiptRequiredOver);
        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => s.Harness.Get<ITimesheetService>().Submit(id, s.Sign));
        Assert.Contains($"Expenses.{hotel.ExpenseId}", ex.Errors.Keys);
        Assert.Contains("Add a receipt to the lodging expense", ex.Errors[$"Expenses.{hotel.ExpenseId}"].Single().Message);

        var withReceipt = await expenses.AddReceipt(id, hotel.ExpenseId, new AddReceiptModel { FileName = "r.png", ContentType = "image/png", Content = ExpenseSeed.Png });
        Assert.False(withReceipt.NeedsReceipt);
        Assert.Equal(TimesheetStatusConstants.Submitted, (await s.Harness.Get<ITimesheetService>().Submit(id, s.Sign)).Status);
    }

    [Fact]
    public async Task AFacilityCanRaiseOrLowerTheReceiptThreshold()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.Admin);
        await s.Harness.Get<IExpenseRuleService>().Save(s.Facility.Id, new SaveExpenseRulesModel
        {
            Policies = [new SaveExpensePolicyModel { ExpenseType = ExpenseTypeConstants.Travel, ReceiptRequiredOver = 20m }],
        });
        var id = await Draft(s);

        var cab = await s.Harness.Get<IExpenseService>().Add(id, Money(ExpenseTypeConstants.Travel, 25m));

        Assert.True(cab.NeedsReceipt);
        Assert.Equal(20m, cab.ReceiptRequiredOver);
    }

    [Fact]
    public async Task MileageRateRows_AreStaffOnly_AndTwoRowsCannotShareADate()
    {
        using var s = await Scenario.Create();
        var rates = s.Harness.Get<IMileageRateService>();
        s.Harness.SignInAs(s.ClinicianUser);
        await Assert.ThrowsAsync<ForbiddenException>(() => rates.List());

        s.Harness.SignInAs(s.Admin);
        var model = new SaveMileageRateModel { Scope = MileageRateScopeConstants.Facility, FacilityId = s.Facility.Id, EffectiveFrom = new LocalDate(2027, 1, 1), CentsPerMile = 75.5m };
        var created = await rates.Create(model);
        Assert.Equal("Lakeside", created.FacilityName);
        await Assert.ThrowsAsync<RequestValidationException>(() => rates.Create(model));
        Assert.Contains(await rates.List(), x => x.MileageRateId == created.MileageRateId);
        await rates.Delete(created.MileageRateId);
        Assert.DoesNotContain(await rates.List(), x => x.MileageRateId == created.MileageRateId);
    }
}

/// <summary>Corrections to approved expenses, and how they settle on the next invoice and payroll batch (Step 32).</summary>
public class ExpenseCorrectionTests
{
    private static CreateInvoiceDraftModel Week(Scenario s, LocalDate? start = null)
        => new() { FacilityId = s.Facility.Id, PeriodStart = start ?? Scenario.Monday, PeriodEnd = (start ?? Scenario.Monday).PlusDays(6) };

    private static CreatePayrollBatchModel NextPeriod()
        => new() { PeriodStart = Scenario.Monday.PlusDays(7), PeriodEnd = Scenario.Monday.PlusDays(13) };

    /// <summary>An approved week with a billable $118.00 hotel night; returns the timesheet and the expense.</summary>
    private static async Task<(Guid TimesheetId, Guid ExpenseId)> ApprovedWithHotel(Scenario s)
    {
        s.Harness.SignInAs(s.ClinicianUser);
        var timesheet = await s.FilledTimesheet();
        await ExpenseSeed.Lodging(s, timesheet.TimesheetId);
        await s.Submit(timesheet.TimesheetId);
        s.Harness.SignInAs(s.Approver);
        await s.Harness.Get<IApprovalService>().Approve(timesheet.TimesheetId, s.Approval);
        var expense = await s.Context.Expense.AsNoTracking().SingleAsync(x => x.TimesheetId == timesheet.TimesheetId);
        return (timesheet.TimesheetId, expense.Id);
    }

    private static RequestExpenseCorrectionModel Fix(decimal amount, string reason = "Receipt shows a lower rate")
        => new()
        {
            ExpenseType = ExpenseTypeConstants.Lodging,
            ExpenseDate = Scenario.Monday.PlusDays(1),
            Description = "Hotel, one night",
            Amount = amount,
            IsBillable = true,
            Reason = reason,
        };

    private static async Task<Guid> Request(Scenario s, Guid timesheetId, Guid expenseId, decimal amount)
    {
        s.Harness.SignInAs(s.ClinicianUser);
        var correction = await s.Harness.Get<IExpenseCorrectionService>().Request(timesheetId, expenseId, Fix(amount));
        return correction.ExpenseId;
    }

    private static async Task Approve(Scenario s, Guid timesheetId, Guid correctionId)
    {
        s.Harness.SignInAs(s.Approver);
        await s.Harness.Get<IExpenseCorrectionService>().Approve(timesheetId, correctionId);
    }

    [Fact]
    public async Task APendingCorrection_ChangesNothing_UntilItIsApproved()
    {
        using var s = await Scenario.Create();
        var (id, expenseId) = await ApprovedWithHotel(s);

        var correctionId = await Request(s, id, expenseId, 100m);

        var pending = await s.Harness.Get<IExpenseService>().List(id);
        Assert.Equal(CorrectionStatusConstants.Pending, pending.Single(x => x.ExpenseId == correctionId).CorrectionStatus);
        Assert.False(pending.Single(x => x.ExpenseId == correctionId).IsEffective);
        Assert.True(pending.Single(x => x.ExpenseId == expenseId).IsEffective);
        Assert.Equal(118m, (await s.Harness.Get<ITimesheetService>().Get(id)).ExpenseTotal);

        await Approve(s, id, correctionId);

        var after = await s.Harness.Get<IExpenseService>().List(id);
        Assert.False(after.Single(x => x.ExpenseId == expenseId).IsEffective);
        Assert.True(after.Single(x => x.ExpenseId == correctionId).IsEffective);
        Assert.Equal(100m, (await s.Harness.Get<ITimesheetService>().Get(id)).ExpenseTotal);
    }

    [Fact]
    public async Task ACorrection_NeedsAReason_AnApprovedTimesheet_AndOnlyOneIsWaitingAtATime()
    {
        using var s = await Scenario.Create();
        s.Harness.SignInAs(s.ClinicianUser);
        var draft = await s.FilledTimesheet();
        await ExpenseSeed.Lodging(s, draft.TimesheetId);
        var draftExpense = await s.Context.Expense.AsNoTracking().SingleAsync(x => x.TimesheetId == draft.TimesheetId);
        var corrections = s.Harness.Get<IExpenseCorrectionService>();

        await Assert.ThrowsAsync<RequestValidationException>(() => corrections.Request(draft.TimesheetId, draftExpense.Id, Fix(100m)));

        await s.Submit(draft.TimesheetId);
        s.Harness.SignInAs(s.Approver);
        await s.Harness.Get<IApprovalService>().Approve(draft.TimesheetId, s.Approval);
        s.Harness.SignInAs(s.ClinicianUser);

        Assert.Throws<RequestValidationException>(() => Fix(100m, reason: "").Validate());
        await corrections.Request(draft.TimesheetId, draftExpense.Id, Fix(100m));
        await Assert.ThrowsAsync<RequestValidationException>(() => corrections.Request(draft.TimesheetId, draftExpense.Id, Fix(90m)));
    }

    [Fact]
    public async Task ARejectedOrWithdrawnCorrection_NeverCounts()
    {
        using var s = await Scenario.Create();
        var (id, expenseId) = await ApprovedWithHotel(s);
        var corrections = s.Harness.Get<IExpenseCorrectionService>();

        var first = await Request(s, id, expenseId, 100m);
        s.Harness.SignInAs(s.Approver);
        await corrections.Reject(id, first, new RejectModel { Reason = "Receipt says $118" });
        var second = await Request(s, id, expenseId, 90m);
        s.Harness.SignInAs(s.ClinicianUser);
        await corrections.Withdraw(id, second);

        Assert.Equal(118m, (await s.Harness.Get<ITimesheetService>().Get(id)).ExpenseTotal);
        var statuses = (await s.Harness.Get<IExpenseService>().List(id)).Where(x => x.AdjustsExpenseId == expenseId).Select(x => x.CorrectionStatus).ToList();
        Assert.Equal([CorrectionStatusConstants.Rejected, CorrectionStatusConstants.Rejected], statuses);
    }

    [Fact]
    public async Task ACorrectionAfterInvoicing_IsACreditOnTheNextInvoice_AndIsBilledOnlyOnce()
    {
        using var s = await Scenario.Create();
        var (id, expenseId) = await ApprovedWithHotel(s);
        s.Harness.SignInAs(s.Billing);
        var invoices = s.Harness.Get<IInvoiceService>();
        var first = await invoices.Issue((await invoices.CreateDraft(Week(s))).InvoiceId, new IssueInvoiceModel());
        Assert.Equal(2600m + 118m, first.Total);
        var correctionId = await Request(s, id, expenseId, 100m);
        await Approve(s, id, correctionId);
        s.Harness.SignInAs(s.Billing);

        var next = await invoices.CreateDraft(Week(s, Scenario.Monday.PlusDays(7)));

        var credit = Assert.Single(next.Lines);
        Assert.Equal(InvoiceLineKindConstants.Adjustment, credit.Kind);
        Assert.Equal(-18m, credit.Amount);
        Assert.Contains("Credit for correction", credit.Description);
        Assert.Equal(-18m, next.Total);
        Assert.Equal(2600m + 118m, (await invoices.Get(first.InvoiceId)).Total); // the issued invoice is untouched

        await invoices.Issue(next.InvoiceId, new IssueInvoiceModel());
        // Nothing is left to bill: the correction was settled by the credit.
        await Assert.ThrowsAsync<RequestValidationException>(() => invoices.CreateDraft(Week(s, Scenario.Monday.PlusDays(14))));
    }

    [Fact]
    public async Task ACorrectionAfterPayroll_IsAnAdjustmentInTheNextBatch()
    {
        using var s = await Scenario.Create();
        var (id, expenseId) = await ApprovedWithHotel(s);
        s.Harness.SignInAs(s.Payroll);
        var payroll = s.Harness.Get<IPayrollBatchService>();
        var first = await payroll.CreateDraft(new CreatePayrollBatchModel { PeriodStart = Scenario.Monday, PeriodEnd = Scenario.Monday.PlusDays(6) });
        Assert.Equal(2000m + 118m, first.TotalAmount);
        await payroll.Export(first.PayrollBatchId);
        var correctionId = await Request(s, id, expenseId, 130m);
        await Approve(s, id, correctionId);
        s.Harness.SignInAs(s.Payroll);

        var next = await payroll.CreateDraft(NextPeriod());

        var line = Assert.Single((await payroll.ListLines(next.PayrollBatchId, new PayrollBatchLineQueryModel())).Items);
        Assert.Equal(PayrollLineKindConstants.Adjustment, line.Kind);
        Assert.Equal(12m, line.Amount); // a debit: the clinician is owed $12.00 more
        Assert.Contains("Debit for correction", line.Description);

        await payroll.Export(next.PayrollBatchId);
        await Assert.ThrowsAsync<RequestValidationException>(() => payroll.CreateDraft(new CreatePayrollBatchModel { PeriodStart = Scenario.Monday.PlusDays(14), PeriodEnd = Scenario.Monday.PlusDays(20) }));
    }

    [Fact]
    public async Task VoidingAnApprovedExpense_CreditsItsFullAmount_OnBothSides()
    {
        using var s = await Scenario.Create();
        var (id, expenseId) = await ApprovedWithHotel(s);
        s.Harness.SignInAs(s.Billing);
        var invoices = s.Harness.Get<IInvoiceService>();
        await invoices.Issue((await invoices.CreateDraft(Week(s))).InvoiceId, new IssueInvoiceModel());
        s.Harness.SignInAs(s.Payroll);
        var payroll = s.Harness.Get<IPayrollBatchService>();
        await payroll.Export((await payroll.CreateDraft(new CreatePayrollBatchModel { PeriodStart = Scenario.Monday, PeriodEnd = Scenario.Monday.PlusDays(6) })).PayrollBatchId);

        s.Harness.SignInAs(s.ClinicianUser);
        var voided = await s.Harness.Get<IExpenseCorrectionService>().RequestVoid(id, expenseId, new RequestExpenseVoidModel { Reason = "Booked by the facility instead" });
        Assert.True(voided.IsVoid);
        await Approve(s, id, voided.ExpenseId);

        Assert.Equal(0m, (await s.Harness.Get<ITimesheetService>().Get(id)).ExpenseTotal);
        s.Harness.SignInAs(s.Billing);
        Assert.Equal(-118m, Assert.Single((await invoices.CreateDraft(Week(s, Scenario.Monday.PlusDays(7)))).Lines).Amount);
        s.Harness.SignInAs(s.Payroll);
        var batch = await payroll.CreateDraft(NextPeriod());
        Assert.Equal(-118m, Assert.Single((await payroll.ListLines(batch.PayrollBatchId, new PayrollBatchLineQueryModel())).Items).Amount);
    }

    [Fact]
    public async Task ACorrectionApprovedBeforeInvoicing_IsSimplyTheAmountThatIsBilled()
    {
        using var s = await Scenario.Create();
        var (id, expenseId) = await ApprovedWithHotel(s);
        var correctionId = await Request(s, id, expenseId, 100m);
        await Approve(s, id, correctionId);
        s.Harness.SignInAs(s.Billing);

        var draft = await s.Harness.Get<IInvoiceService>().CreateDraft(Week(s));

        Assert.Equal(100m, Assert.Single(draft.Lines, x => x.Kind == InvoiceLineKindConstants.Expense).Amount);
        Assert.DoesNotContain(draft.Lines, x => x.Kind == InvoiceLineKindConstants.Adjustment);
        Assert.Equal(2600m + 100m, draft.Total);
    }

    [Fact]
    public async Task ACorrectionThatCrossesFacilityCaps_IsRefusedAtRequest()
    {
        using var s = await Scenario.Create();
        var (id, expenseId) = await ApprovedWithHotel(s);
        s.Harness.SignInAs(s.Admin);
        await s.Harness.Get<IExpenseRuleService>().Save(s.Facility.Id, new SaveExpenseRulesModel
        {
            Policies = [new SaveExpensePolicyModel { ExpenseType = ExpenseTypeConstants.Lodging, MaxPerItem = 120m }],
        });
        s.Harness.SignInAs(s.ClinicianUser);

        await Assert.ThrowsAsync<RequestValidationException>(() => s.Harness.Get<IExpenseCorrectionService>().Request(id, expenseId, Fix(125m)));
        await s.Harness.Get<IExpenseCorrectionService>().Request(id, expenseId, Fix(119m));
    }

    [Fact]
    public async Task ADecision_NeedsTheApproverOfThatFacility()
    {
        using var s = await Scenario.Create();
        var (id, expenseId) = await ApprovedWithHotel(s);
        var correctionId = await Request(s, id, expenseId, 100m);

        s.Harness.SignInAs(s.OtherApprover);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => s.Harness.Get<IExpenseCorrectionService>().Approve(id, correctionId));
        s.Harness.SignInAs(s.ClinicianUser);
        await Assert.ThrowsAsync<ForbiddenException>(() => s.Harness.Get<IExpenseCorrectionService>().Approve(id, correctionId));
    }
}
