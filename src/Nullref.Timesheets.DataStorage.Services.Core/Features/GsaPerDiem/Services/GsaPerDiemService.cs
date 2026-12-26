using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.GsaPerDiem.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.GsaPerDiem.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.GsaPerDiem.Services;

public interface IGsaPerDiemService
{
    [QueryMethod]
    Task<GsaLimitModel> Limit(Guid assignmentId, LocalDate date);
}

/// <summary>The federal lodging and meals maximums for an assignment's facility, so the rate card editor can show them beside the stipend fields.</summary>
[ScopedLifetime]
public class GsaPerDiemService : ServiceBase, IGsaPerDiemService
{
    public GsaPerDiemService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<GsaLimitModel> Limit(Guid assignmentId, LocalDate date)
    {
        await RequirePermission(PermissionConstants.RateCardManage);

        var facility = await _context.Assignment
            .AsNoTracking()
            .Where(x => x.Id == assignmentId)
            .Select(x => new { x.Facility.City, x.Facility.State })
            .FirstOrDefaultAsync();
        if (facility is null)
            throw new EntityNotFoundException(nameof(_context.Assignment));

        var rates = await GsaLimits.Resolve(_context, facility.State, facility.City, date);
        return new GsaLimitModel
        {
            FiscalYear = rates.FiscalYear,
            Locality = rates.Locality,
            State = rates.IsStandard ? facility.State : rates.State,
            Lodging = rates.LodgingFor(date.Month),
            MealsAndIncidentals = rates.MealsAndIncidentals,
            IsStandardRate = rates.IsStandard,
        };
    }
}
