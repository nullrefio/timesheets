using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Clinician.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Clinician.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Clinician.Services;

public interface IClinicianService
{
    [QueryMethod]
    Task<List<ClinicianModel>> List();
    [QueryMethod("Find")]
    Task<ClinicianModel> Get(Guid clinicianId);
    [CommandMethod]
    Task<ClinicianModel> Create(SaveClinicianModel model);
    [CommandMethod]
    Task<ClinicianModel> Update(Guid clinicianId, SaveClinicianModel model);
}

/// <summary>
/// Clinician records. Agency staff with <c>ClinicianView</c> see all; a clinician sees only their own
/// record; anyone else is refused. Writes need <c>ClinicianManage</c>. Deactivate, never delete.
/// </summary>
[ScopedLifetime]
public class ClinicianService : ServiceBase, IClinicianService
{
    public ClinicianService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<List<ClinicianModel>> List()
    {
        var items = await (await Visible())
            .OrderBy(x => x.LastName).ThenBy(x => x.FirstName)
            .ToListAsync();

        return items.Select(x => x.ToModel()).ToList();
    }

    public async Task<ClinicianModel> Get(Guid clinicianId)
    {
        var entity = await (await Visible())
            .FirstOrDefaultAsync(x => x.Id == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.Clinician));

        return entity.ToModel();
    }

    public async Task<ClinicianModel> Create(SaveClinicianModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.ClinicianManage);
        await ValidateAccountLink(null, model);

        var entity = new DbEntity.Clinician();
        Apply(entity, model);

        _context.Clinician.Add(entity);
        await _context.SaveChangesAsync();

        return entity.ToModel();
    }

    public async Task<ClinicianModel> Update(Guid clinicianId, SaveClinicianModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.ClinicianManage);

        var entity = await _context.Clinician
            .FirstOrDefaultAsync(x => x.Id == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.Clinician));

        await ValidateAccountLink(clinicianId, model);

        Apply(entity, model);
        await _context.SaveChangesAsync();

        return entity.ToModel();
    }

    private async Task<IQueryable<DbEntity.Clinician>> Visible()
    {
        var caller = await RequirePermission(PermissionConstants.ClinicianView);
        var query = _context.Clinician.AsNoTracking();

        if (caller.Role == UserRoleConstants.Clinician)
            return query.Where(x => x.AppUserId == caller.Id);

        return query;
    }

    private async Task ValidateAccountLink(Guid? clinicianId, SaveClinicianModel model)
    {
        if (!string.IsNullOrWhiteSpace(model.PayrollFileNumber))
        {
            var number = model.PayrollFileNumber.Trim();
            var used = await _context.Clinician.AnyAsync(x => x.PayrollFileNumber == number && x.Id != clinicianId);
            if (used)
                throw new RequestValidationException(nameof(model.PayrollFileNumber), "Another clinician already has that payroll file number.");
        }

        if (model.AppUserId is null)
            return;

        var user = await _context.AppUser
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == model.AppUserId)
            .ThrowIfNotFoundAsync(nameof(_context.AppUser));

        if (user.Role != UserRoleConstants.Clinician)
            throw new RequestValidationException(nameof(model.AppUserId), "The account does not have the Clinician role.");

        var taken = await _context.Clinician
            .AnyAsync(x => x.AppUserId == model.AppUserId && x.Id != clinicianId);
        if (taken)
            throw new EntityExistsException(nameof(_context.Clinician));
    }

    private static void Apply(DbEntity.Clinician entity, SaveClinicianModel model)
    {
        entity.AppUserId = model.AppUserId;
        entity.FirstName = model.FirstName;
        entity.LastName = model.LastName;
        entity.Email = model.Email;
        entity.Phone = model.Phone;
        entity.Npi = model.Npi;
        entity.PayrollFileNumber = string.IsNullOrWhiteSpace(model.PayrollFileNumber) ? null : model.PayrollFileNumber;
        entity.WorkerType = model.WorkerType;
        entity.IsActive = model.IsActive;
    }
}
