using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayCalculation.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.PayCalculation.Services;

public interface ITimesheetPayService
{
    [QueryMethod]
    Task<TimesheetPayModel> GetPay(Guid timesheetId);
}

/// <summary>
/// Reads the stored calculation for a timesheet the caller can see. What each figure shows follows the
/// role: <c>PayRateView</c> sees pay rates and amounts, <c>BillRateView</c> sees bill rates and amounts, and a
/// role with neither is refused. Lines exist once a timesheet has been approved; before that the list is empty.
/// </summary>
[ScopedLifetime]
public class TimesheetPayService : ServiceBase, ITimesheetPayService
{
    public TimesheetPayService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<TimesheetPayModel> GetPay(Guid timesheetId)
    {
        var caller = await GetCaller();
        var canSeePay = RolePermissions.Has(caller.Role, PermissionConstants.PayRateView);
        var canSeeBill = RolePermissions.Has(caller.Role, PermissionConstants.BillRateView);

        if (!canSeePay && !canSeeBill)
            throw new ForbiddenException();

        if (!await (await VisibleTimesheets()).AnyAsync(x => x.Id == timesheetId))
            throw new EntityNotFoundException(nameof(_context.Timesheet));

        var lines = await _context.CalculatedLine
            .AsNoTracking()
            .Where(x => x.TimesheetId == timesheetId)
            .OrderBy(x => x.SortOrder)
            .ToListAsync();

        var expenses = DerivedTotals.EffectiveExpenses(await _context.Expense
            .AsNoTracking()
            .Where(x => x.TimesheetId == timesheetId)
            .ToListAsync()).ToList();

        return new TimesheetPayModel
        {
            TimesheetId = timesheetId,
            Lines = lines.Select(x => new CalculatedLineModel
            {
                RateType = x.RateType,
                Minutes = x.Minutes,
                Units = x.Units,
                PayRate = canSeePay ? x.PayRate : null,
                PayAmount = canSeePay ? x.PayAmount : null,
                BillRate = canSeeBill ? x.BillRate : null,
                BillAmount = canSeeBill ? x.BillAmount : null,
            }).ToList(),
            TotalPay = canSeePay ? lines.Sum(x => x.PayAmount) : null,
            TotalBill = canSeeBill ? lines.Sum(x => x.BillAmount) : null,
            ExpenseTotal = canSeePay ? expenses.Sum(x => x.PayAmount) : null,
            BillableExpenseTotal = canSeeBill ? expenses.Where(x => x.IsBillable).Sum(x => x.BillAmount) : null,
        };
    }
}
