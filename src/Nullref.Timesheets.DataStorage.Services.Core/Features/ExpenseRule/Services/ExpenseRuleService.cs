using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ExpenseRule.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.ExpenseRule.Services;

public interface IExpenseRuleService
{
    [QueryMethod]
    Task<ExpenseRulesModel> Get(Guid facilityId);
    [CommandMethod]
    Task<ExpenseRulesModel> Save(Guid facilityId, SaveExpenseRulesModel model);
}

/// <summary>
/// A facility's expense rules (PLAN.md Step 32): the markup added to what it is billed for a billable expense, and per-type limits
/// (most per item, most per day, receipt required over an amount). Agency staff with <c>FacilityManage</c> read and replace them; the
/// rules are applied by <c>ExpenseRules</c> whenever an expense is saved, corrected or submitted. Changing them never reprices an
/// expense that was already saved.
/// </summary>
[ScopedLifetime]
public class ExpenseRuleService : ServiceBase, IExpenseRuleService
{
    public ExpenseRuleService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<ExpenseRulesModel> Get(Guid facilityId)
    {
        await RequirePermission(PermissionConstants.FacilityManage);

        var facility = await _context.Facility.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == facilityId)
            .ThrowIfNotFoundAsync(nameof(_context.Facility));

        return await Load(facility);
    }

    public async Task<ExpenseRulesModel> Save(Guid facilityId, SaveExpenseRulesModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.FacilityManage);

        var facility = await _context.Facility
            .FirstOrDefaultAsync(x => x.Id == facilityId)
            .ThrowIfNotFoundAsync(nameof(_context.Facility));

        facility.ExpenseMarkupPercent = model.ExpenseMarkupPercent;

        var existing = await _context.ExpensePolicy.Where(x => x.FacilityId == facilityId).ToListAsync();
        _context.ExpensePolicy.RemoveRange(existing.Where(x => model.Policies.All(p => p.ExpenseType != x.ExpenseType)));

        foreach (var item in model.Policies)
        {
            var entity = existing.FirstOrDefault(x => x.ExpenseType == item.ExpenseType);
            if (entity is null)
            {
                entity = new DbEntity.ExpensePolicy { FacilityId = facilityId, ExpenseType = item.ExpenseType };
                _context.ExpensePolicy.Add(entity);
            }

            entity.MaxPerItem = item.MaxPerItem;
            entity.MaxPerDay = item.MaxPerDay;
            entity.ReceiptRequiredOver = item.ReceiptRequiredOver;
        }

        await _context.SaveChangesAsync();
        return await Load(facility);
    }

    private async Task<ExpenseRulesModel> Load(DbEntity.Facility facility)
    {
        var policies = await _context.ExpensePolicy.AsNoTracking()
            .Where(x => x.FacilityId == facility.Id)
            .OrderBy(x => x.ExpenseType)
            .ToListAsync();

        return new ExpenseRulesModel
        {
            FacilityId = facility.Id,
            ExpenseMarkupPercent = facility.ExpenseMarkupPercent,
            DefaultReceiptRequiredOver = DbEntity.ExpensePolicy.DefaultReceiptRequiredOver,
            Policies = policies.Select(x => new ExpensePolicyModel
            {
                ExpenseType = x.ExpenseType,
                MaxPerItem = x.MaxPerItem,
                MaxPerDay = x.MaxPerDay,
                ReceiptRequiredOver = x.ReceiptRequiredOver,
            }).ToList(),
        };
    }
}
