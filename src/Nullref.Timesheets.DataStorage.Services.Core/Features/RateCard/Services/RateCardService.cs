using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Audit.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.RateCard.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.RateCard.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.RateCard.Services;

public interface IRateCardService
{
    [QueryMethod]
    Task<List<RateCardModel>> List(Guid assignmentId);
    [CommandMethod]
    Task<RateCardModel> Create(Guid assignmentId, SaveRateCardModel model);
    [CommandMethod]
    Task<RateCardModel> Update(Guid assignmentId, Guid rateCardId, SaveRateCardModel model);
    [CommandMethod]
    Task Delete(Guid assignmentId, Guid rateCardId);
}

/// <summary>
/// Pay and bill rates for an assignment, by date range.
/// </summary>
/// <remarks>
/// <para>
/// A card cannot overlap another card of the same assignment on any rate type they share
/// (<c>docs/pay-rules.md</c>: the rate is chosen by the shift's start date, so two cards in force on one
/// date for one rate type would be ambiguous). Cards for different rate types may overlap freely.
/// </para>
/// <para>
/// Rate visibility follows the role: <c>PayRateView</c> shows pay rates, <c>BillRateView</c> shows
/// bill rates, and a role with neither cannot read cards at all. Editing a card changes what future
/// calculations use; it never rewrites an issued invoice or a closed payroll batch.
/// </para>
/// </remarks>
[ScopedLifetime]
public class RateCardService : ServiceBase, IRateCardService
{
    public RateCardService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<List<RateCardModel>> List(Guid assignmentId)
    {
        var caller = await GetCaller();
        var (canSeePay, canSeeBill) = RateVisibility(caller.Role);

        if (!canSeePay && !canSeeBill)
            throw new ForbiddenException();

        await EnsureAssignmentVisible(assignmentId);

        var cards = await _context.RateCard
            .AsNoTracking()
            .Include(x => x.RateLineList)
            .Where(x => x.AssignmentId == assignmentId)
            .OrderBy(x => x.EffectiveFrom)
            .ToListAsync();

        return cards.Select(x => x.ToModel(canSeePay, canSeeBill)).ToList();
    }

    public async Task<RateCardModel> Create(Guid assignmentId, SaveRateCardModel model)
    {
        model.Validate();
        var caller = await RequirePermission(PermissionConstants.RateCardManage);
        await EnsureAssignmentVisible(assignmentId);
        await ThrowIfOverlap(assignmentId, null, model);

        var card = new DbEntity.RateCard { AssignmentId = assignmentId };
        Apply(card, model);

        _context.RateCard.Add(card);
        RecordAudit(caller, AuditEntityKindConstants.RateCard, card.Id, AuditActionConstants.RateCardCreated,
            $"Added rate card {Label(card)}.", AuditChange.Created(Snapshot(card)), assignmentId);
        await _context.SaveChangesAsync();

        return card.ToModel(true, true);
    }

    public async Task<RateCardModel> Update(Guid assignmentId, Guid rateCardId, SaveRateCardModel model)
    {
        model.Validate();
        var caller = await RequirePermission(PermissionConstants.RateCardManage);

        var card = await _context.RateCard
            .Include(x => x.RateLineList)
            .FirstOrDefaultAsync(x => x.Id == rateCardId && x.AssignmentId == assignmentId)
            .ThrowIfNotFoundAsync(nameof(_context.RateCard));

        await ThrowIfOverlap(assignmentId, rateCardId, model);
        var before = Snapshot(card);

        // Match lines by rate type: (card, rate type) is unique, so a delete-and-reinsert in one save
        // could trip the index depending on statement order.
        card.Name = model.Name;
        card.EffectiveFrom = model.EffectiveFrom.ToDateOnly();
        card.EffectiveTo = model.EffectiveTo?.ToDateOnly();

        var wanted = model.Lines.ToDictionary(x => x.RateType);
        foreach (var existing in card.RateLineList.ToList())
        {
            if (wanted.TryGetValue(existing.RateType, out var line))
            {
                existing.PayRate = line.PayRate;
                existing.BillRate = line.BillRate;
                existing.StipendUnit = UnitOf(line);
                wanted.Remove(existing.RateType);
            }
            else
            {
                _context.RateLine.Remove(existing);
            }
        }

        foreach (var line in wanted.Values)
            card.RateLineList.Add(new DbEntity.RateLine { RateType = line.RateType, PayRate = line.PayRate, BillRate = line.BillRate, StipendUnit = UnitOf(line) });

        var changes = AuditChange.Diff(before, Snapshot(card));
        if (changes.Count > 0)
            RecordAudit(caller, AuditEntityKindConstants.RateCard, card.Id, AuditActionConstants.RateCardChanged,
                $"Changed rate card {Label(card)}.", changes, assignmentId);

        await _context.SaveChangesAsync();

        return card.ToModel(true, true);
    }

    public async Task Delete(Guid assignmentId, Guid rateCardId)
    {
        var caller = await RequirePermission(PermissionConstants.RateCardManage);

        var card = await _context.RateCard
            .Include(x => x.RateLineList)
            .FirstOrDefaultAsync(x => x.Id == rateCardId && x.AssignmentId == assignmentId)
            .ThrowIfNotFoundAsync(nameof(_context.RateCard));

        // Once a timesheet exists the card may have priced it, and deleting the card would make the
        // history unexplainable. End-date it instead.
        if (await _context.Timesheet.AnyAsync(x => x.AssignmentId == assignmentId))
            throw new EntityInUseException(nameof(_context.RateCard));

        RecordAudit(caller, AuditEntityKindConstants.RateCard, card.Id, AuditActionConstants.RateCardDeleted,
            $"Deleted rate card {Label(card)}.", AuditChange.Removed(Snapshot(card)), assignmentId);

        _context.RateLine.RemoveRange(card.RateLineList);
        _context.RateCard.Remove(card);
        await _context.SaveChangesAsync();
    }

    private static string Label(DbEntity.RateCard card)
        => string.IsNullOrWhiteSpace(card.Name) ? $"from {AuditText.Date(card.EffectiveFrom)}" : $"\"{card.Name}\"";

    /// <summary>The card as a person would read it: name, dates, and a pay and bill rate for each rate type.</summary>
    private static Dictionary<string, string?> Snapshot(DbEntity.RateCard card)
    {
        var values = new Dictionary<string, string?>
        {
            ["Name"] = card.Name,
            ["Effective from"] = AuditText.Date(card.EffectiveFrom),
            ["Effective to"] = AuditText.Date(card.EffectiveTo),
        };

        foreach (var line in card.RateLineList.OrderBy(x => x.RateType))
        {
            var type = AuditText.Enum(line.RateType);
            values[$"{type} pay rate"] = AuditText.Money(line.PayRate);
            values[$"{type} bill rate"] = AuditText.Money(line.BillRate);
        }

        return values;
    }

    private static (bool Pay, bool Bill) RateVisibility(UserRoleConstants role)
        => (RolePermissions.Has(role, PermissionConstants.PayRateView), RolePermissions.Has(role, PermissionConstants.BillRateView));

    private async Task EnsureAssignmentVisible(Guid assignmentId)
    {
        var visible = await (await VisibleAssignments()).AnyAsync(x => x.Id == assignmentId);
        if (!visible)
            throw new EntityNotFoundException(nameof(_context.Assignment));
    }

    /// <summary>The unit only means something on a stipend line; any other line stores none.</summary>
    private static StipendUnitConstants? UnitOf(SaveRateLineModel line)
        => Nullref.Timesheets.Infrastructure.PayEngine.PayCalculator.IsStipend(line.RateType) ? line.StipendUnit : null;

    private static void Apply(DbEntity.RateCard card, SaveRateCardModel model)
    {
        card.Name = model.Name;
        card.EffectiveFrom = model.EffectiveFrom.ToDateOnly();
        card.EffectiveTo = model.EffectiveTo?.ToDateOnly();

        foreach (var line in model.Lines)
        {
            card.RateLineList.Add(new DbEntity.RateLine
            {
                RateType = line.RateType,
                PayRate = line.PayRate,
                BillRate = line.BillRate,
                StipendUnit = UnitOf(line),
            });
        }
    }

    /// <summary>Rejects a card whose dates overlap another card of the assignment on a shared rate type.</summary>
    private async Task ThrowIfOverlap(Guid assignmentId, Guid? exceptRateCardId, SaveRateCardModel model)
    {
        var from = model.EffectiveFrom.ToDateOnly();
        var to = model.EffectiveTo?.ToDateOnly() ?? DateOnly.MaxValue;
        var types = model.Lines.Select(x => x.RateType).ToList();

        var clash = await _context.RateCard
            .AsNoTracking()
            .Where(x => x.AssignmentId == assignmentId && x.Id != exceptRateCardId)
            .Where(x => x.EffectiveFrom <= to && (x.EffectiveTo == null || x.EffectiveTo >= from))
            .Where(x => x.RateLineList.Any(l => types.Contains(l.RateType)))
            .Select(x => new { x.Name, x.EffectiveFrom })
            .FirstOrDefaultAsync();

        if (clash is not null)
            throw new RequestValidationException(nameof(model.EffectiveFrom), $"The dates overlap the rate card \"{clash.Name ?? clash.EffectiveFrom.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)}\" for the same rate type.");
    }
}
