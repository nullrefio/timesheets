using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Services;

public interface IAttestationService
{
    [QueryMethod]
    Task<List<AttestationModel>> List(Guid timesheetId);
}

/// <summary>Who signed a timesheet and when. Anyone who can see the timesheet can see its signatures.</summary>
[ScopedLifetime]
public class AttestationService : ServiceBase, IAttestationService
{
    public AttestationService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<List<AttestationModel>> List(Guid timesheetId)
    {
        var visible = await (await VisibleTimesheets()).AnyAsync(x => x.Id == timesheetId);
        if (!visible)
            throw new EntityNotFoundException(nameof(_context.Timesheet));

        var rows = await _context.TimesheetAttestation
            .AsNoTracking()
            .Where(x => x.TimesheetId == timesheetId)
            .OrderBy(x => x.AttestedTimestamp)
            .ToListAsync();

        return rows.Select(x => x.ToModel()).ToList();
    }
}
