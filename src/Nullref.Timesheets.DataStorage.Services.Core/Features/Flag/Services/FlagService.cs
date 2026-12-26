using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Flag.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Flag.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Flag.Services;

public interface IFlagService
{
    [QueryMethod]
    Task<List<TimesheetFlagModel>> List(Guid timesheetId);
    [CommandMethod]
    Task<TimesheetFlagModel> Acknowledge(Guid timesheetId, Guid flagId, SaveFlagAcknowledgementModel model);
}

/// <summary>
/// The review panel's data and the "I looked at this" action. Flags are for the people who decide a timesheet: approvers at the facility and agency staff.
/// A clinician does not see them. Acknowledging needs <c>TimesheetApprove</c>; it records who, when and an optional note, and changes nothing else.
/// </summary>
[ScopedLifetime]
public class FlagService : ServiceBase, IFlagService
{
    public FlagService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<List<TimesheetFlagModel>> List(Guid timesheetId)
    {
        await RequireReviewer();
        await EnsureVisible(timesheetId);

        var items = await _context.TimesheetFlag
            .AsNoTracking()
            .Where(x => x.TimesheetId == timesheetId)
            .OrderByDescending(x => x.Severity).ThenBy(x => x.Kind).ThenBy(x => x.Fingerprint)
            .ToListAsync();

        return items.Select(x => x.ToModel()).ToList();
    }

    public async Task<TimesheetFlagModel> Acknowledge(Guid timesheetId, Guid flagId, SaveFlagAcknowledgementModel model)
    {
        model.Validate();
        var caller = await RequirePermission(PermissionConstants.TimesheetApprove);
        await EnsureVisible(timesheetId);

        var flag = await _context.TimesheetFlag
            .FirstOrDefaultAsync(x => x.Id == flagId && x.TimesheetId == timesheetId)
            .ThrowIfNotFoundAsync(nameof(_context.TimesheetFlag));

        if (flag.AcknowledgedTimestamp is null)
        {
            flag.AcknowledgedTimestamp = _dateService.CurrentDate;
            flag.AcknowledgedByUserId = caller.Id;
            flag.AcknowledgedByName = caller.DisplayName;
            flag.AcknowledgementNote = string.IsNullOrWhiteSpace(model.Note) ? null : model.Note;
            await _context.SaveChangesAsync();
        }

        return flag.ToModel();
    }

    private async Task RequireReviewer()
    {
        var caller = await GetCaller();
        if (caller.Role == UserRoleConstants.Clinician)
            throw new ForbiddenException();
    }

    private async Task EnsureVisible(Guid timesheetId)
    {
        if (!await (await VisibleTimesheets()).AnyAsync(x => x.Id == timesheetId))
            throw new EntityNotFoundException(nameof(_context.Timesheet));
    }
}
