using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>The hours, line count and W-2 / 1099 split the payroll page shows on each batch card.</summary>
public class PayrollBatchSummaryTests
{
    private static CreatePayrollBatchModel Week()
        => new() { PeriodStart = Scenario.Monday, PeriodEnd = Scenario.Monday.PlusDays(6), PayDate = new LocalDate(2026, 10, 23) };

    [Fact]
    public async Task List_ShowsHoursLinesAndTheW2Split_OfAnW2Clinician()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        s.Harness.SignInAs(s.Payroll);
        var service = s.Harness.Get<IPayrollBatchService>();
        await service.CreateDraft(Week());

        var batch = Assert.Single((await service.List(new PayrollBatchQueryModel())).Items);

        Assert.Equal(40 * 60, batch.TotalMinutes);
        Assert.True(batch.LineCount >= 1);
        Assert.Equal(2000m, batch.W2Amount);
        Assert.Equal(0m, batch.Contractor1099Amount);
        Assert.Equal(batch.TotalAmount, batch.W2Amount + batch.Contractor1099Amount);
    }

    [Fact]
    public async Task ListLines_ReadsOnePageAtATime_AndSaysHowManyThereAre()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        s.Harness.SignInAs(s.Payroll);
        var service = s.Harness.Get<IPayrollBatchService>();
        var draft = await service.CreateDraft(Week());

        var first = await service.ListLines(draft.PayrollBatchId, new PayrollBatchLineQueryModel { PageSize = 1 });

        Assert.Equal(draft.LineCount, first.TotalItems);
        Assert.Single(first.Items);
        Assert.Equal(draft.LineCount, first.TotalPages);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => service.ListLines(Guid.NewGuid(), new PayrollBatchLineQueryModel()));
        await Assert.ThrowsAsync<RequestValidationException>(() => service.ListLines(draft.PayrollBatchId, new PayrollBatchLineQueryModel { PageSize = 101 }));
    }

    [Fact]
    public async Task List_PutsAContractorsPayInThe1099Part()
    {
        using var s = await Scenario.Create();
        await s.ApprovedWeek();
        var clinician = await s.Context.Clinician.SingleAsync(x => x.Id == s.Clinician.Id);
        clinician.WorkerType = WorkerTypeConstants.Contractor1099;
        await s.Context.SaveChangesAsync();
        s.Harness.SignInAs(s.Payroll);
        var service = s.Harness.Get<IPayrollBatchService>();
        var draft = await service.CreateDraft(Week());

        var detail = await service.Get(draft.PayrollBatchId);

        Assert.Equal(0m, detail.W2Amount);
        Assert.Equal(2000m, detail.Contractor1099Amount);
    }
}
