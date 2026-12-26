using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftTemplate.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftTemplate.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftTemplate.Services;

public interface IShiftTemplateService
{
    [QueryMethod]
    Task<List<ShiftTemplateModel>> List(Guid assignmentId);
    [CommandMethod]
    Task<ShiftTemplateModel> Create(Guid assignmentId, SaveShiftTemplateModel model);
    [CommandMethod]
    Task<ShiftTemplateModel> Update(Guid assignmentId, Guid shiftTemplateId, SaveShiftTemplateModel model);
    [CommandMethod]
    Task Delete(Guid assignmentId, Guid shiftTemplateId);
}

/// <summary>
/// The shift patterns on an assignment. Anyone who can see the assignment can list them; the assignment's clinician and agency
/// staff with <c>AssignmentManage</c> can change them. An assignment outside the caller's scope is a 404.
/// </summary>
[ScopedLifetime]
public class ShiftTemplateService : ServiceBase, IShiftTemplateService
{
    public const int MaxPerAssignment = 12;

    public ShiftTemplateService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<List<ShiftTemplateModel>> List(Guid assignmentId)
    {
        await FindVisible(assignmentId);

        var items = await _context.ShiftTemplate
            .AsNoTracking()
            .Where(x => x.AssignmentId == assignmentId)
            .OrderBy(x => x.StartMinute).ThenBy(x => x.Name).ThenBy(x => x.Id)
            .ToListAsync();

        return items.Select(x => x.ToModel()).ToList();
    }

    public async Task<ShiftTemplateModel> Create(Guid assignmentId, SaveShiftTemplateModel model)
    {
        model.Validate();
        await FindWritable(assignmentId);

        if (await _context.ShiftTemplate.CountAsync(x => x.AssignmentId == assignmentId) >= MaxPerAssignment)
            throw new RequestValidationException(nameof(model.Name), $"An assignment can have at most {MaxPerAssignment} shift patterns.");

        var entity = new DbEntity.ShiftTemplate { AssignmentId = assignmentId };
        entity.Apply(model);
        _context.ShiftTemplate.Add(entity);
        await _context.SaveChangesAsync();
        return entity.ToModel();
    }

    public async Task<ShiftTemplateModel> Update(Guid assignmentId, Guid shiftTemplateId, SaveShiftTemplateModel model)
    {
        model.Validate();
        await FindWritable(assignmentId);

        var entity = await _context.ShiftTemplate
            .FirstOrDefaultAsync(x => x.Id == shiftTemplateId && x.AssignmentId == assignmentId)
            .ThrowIfNotFoundAsync(nameof(_context.ShiftTemplate));
        entity.Apply(model);
        await _context.SaveChangesAsync();
        return entity.ToModel();
    }

    public async Task Delete(Guid assignmentId, Guid shiftTemplateId)
    {
        await FindWritable(assignmentId);

        var entity = await _context.ShiftTemplate
            .FirstOrDefaultAsync(x => x.Id == shiftTemplateId && x.AssignmentId == assignmentId)
            .ThrowIfNotFoundAsync(nameof(_context.ShiftTemplate));
        _context.ShiftTemplate.Remove(entity);
        await _context.SaveChangesAsync();
    }

    private async Task FindVisible(Guid assignmentId)
    {
        await (await VisibleAssignments())
            .FirstOrDefaultAsync(x => x.Id == assignmentId)
            .ThrowIfNotFoundAsync(nameof(_context.Assignment));
    }

    /// <summary>The assignment, when the caller is its clinician or staff who manage assignments; otherwise 404 or 403.</summary>
    private async Task FindWritable(Guid assignmentId)
    {
        var caller = await GetCaller();

        if (RolePermissions.IsStaff(caller.Role))
        {
            if (!RolePermissions.Has(caller.Role, PermissionConstants.AssignmentManage))
                throw new ForbiddenException();
            await _context.Assignment.AsNoTracking().FirstOrDefaultAsync(x => x.Id == assignmentId).ThrowIfNotFoundAsync(nameof(_context.Assignment));
            return;
        }

        if (caller.Role != UserRoleConstants.Clinician || !RolePermissions.Has(caller.Role, PermissionConstants.TimesheetRecord))
            throw new ForbiddenException();

        var clinicianId = await GetCallerClinicianId();
        await _context.Assignment.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == assignmentId && x.ClinicianId == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.Assignment));
    }
}
