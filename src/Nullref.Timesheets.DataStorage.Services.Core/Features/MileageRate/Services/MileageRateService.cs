using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.MileageRate.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.MileageRate.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.MileageRate.Services;

public interface IMileageRateService
{
    [QueryMethod]
    Task<List<MileageRateModel>> List();
    [CommandMethod]
    Task<MileageRateModel> Create(SaveMileageRateModel model);
    [CommandMethod]
    Task Delete(Guid mileageRateId);
}

/// <summary>
/// The per-mile rates (PLAN.md N12). The table is seeded with the IRS business rate; staff with <c>RateCardManage</c> add a new row when
/// a rate changes (it applies from its date, so earlier expenses keep the rate they were priced at) and can add a facility row for
/// billing or an assignment row for pay. Deleting a row changes only expenses entered afterwards: a saved expense keeps its amounts.
/// </summary>
[ScopedLifetime]
public class MileageRateService : ServiceBase, IMileageRateService
{
    public MileageRateService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<List<MileageRateModel>> List()
    {
        await RequirePermission(PermissionConstants.RateCardManage);

        var rows = await _context.MileageRate
            .AsNoTracking()
            .Select(x => new
            {
                Rate = x,
                FacilityName = x.Facility == null ? null : x.Facility.Name,
                Label = x.Assignment == null ? null : x.Assignment.Clinician.LastName + ", " + x.Assignment.Clinician.FirstName + " at " + x.Assignment.Facility.Name,
            })
            .ToListAsync();

        return rows
            .OrderBy(x => x.Rate.Scope).ThenBy(x => x.FacilityName).ThenBy(x => x.Label).ThenByDescending(x => x.Rate.EffectiveFrom)
            .Select(x => x.Rate.ToModel(x.FacilityName, x.Label))
            .ToList();
    }

    public async Task<MileageRateModel> Create(SaveMileageRateModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.RateCardManage);

        string? facilityName = null;
        string? label = null;

        if (model.FacilityId is { } facilityId)
        {
            facilityName = (await _context.Facility.AsNoTracking().FirstOrDefaultAsync(x => x.Id == facilityId)
                .ThrowIfNotFoundAsync(nameof(_context.Facility))).Name;
        }

        if (model.AssignmentId is { } assignmentId)
        {
            var assignment = await _context.Assignment.AsNoTracking()
                .Include(x => x.Clinician).Include(x => x.Facility)
                .FirstOrDefaultAsync(x => x.Id == assignmentId)
                .ThrowIfNotFoundAsync(nameof(_context.Assignment));
            label = $"{assignment.Clinician.LastName}, {assignment.Clinician.FirstName} at {assignment.Facility.Name}";
        }

        var from = model.EffectiveFrom.ToDateOnly();
        if (await _context.MileageRate.AnyAsync(x => x.Scope == model.Scope && x.FacilityId == model.FacilityId
                && x.AssignmentId == model.AssignmentId && x.EffectiveFrom == from))
            throw new RequestValidationException(nameof(model.EffectiveFrom), "There is already a rate that starts on that date.");

        var entity = new DbEntity.MileageRate
        {
            Scope = model.Scope,
            FacilityId = model.FacilityId,
            AssignmentId = model.AssignmentId,
            EffectiveFrom = from,
            CentsPerMile = model.CentsPerMile,
        };
        _context.MileageRate.Add(entity);
        await _context.SaveChangesAsync();

        return entity.ToModel(facilityName, label);
    }

    public async Task Delete(Guid mileageRateId)
    {
        await RequirePermission(PermissionConstants.RateCardManage);

        var entity = await _context.MileageRate
            .FirstOrDefaultAsync(x => x.Id == mileageRateId)
            .ThrowIfNotFoundAsync(nameof(_context.MileageRate));

        _context.MileageRate.Remove(entity);
        await _context.SaveChangesAsync();
    }
}
