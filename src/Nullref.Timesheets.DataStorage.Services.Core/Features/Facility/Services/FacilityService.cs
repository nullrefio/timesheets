using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Audit.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Services;

public interface IFacilityService
{
    [QueryMethod]
    Task<List<FacilityModel>> List();
    [QueryMethod("Find")]
    Task<FacilityModel> Get(Guid facilityId);
    [CommandMethod]
    Task<FacilityModel> Create(SaveFacilityModel model);
    [CommandMethod]
    Task<FacilityModel> Update(Guid facilityId, SaveFacilityModel model);
    [QueryMethod]
    Task<List<FacilityApproverModel>> ListApprovers(Guid facilityId);
    [CommandMethod]
    Task<List<FacilityApproverModel>> AddApprover(Guid facilityId, AddFacilityApproverModel model);
    [CommandMethod]
    Task RemoveApprover(Guid facilityId, Guid appUserId);
    [QueryMethod]
    Task<List<HolidayModel>> ListHolidays(Guid facilityId);
    [CommandMethod]
    Task<HolidayModel> AddHoliday(Guid facilityId, SaveHolidayModel model);
    [CommandMethod]
    Task RemoveHoliday(Guid facilityId, Guid holidayId);
}

/// <summary>
/// Facilities, their approvers and their holiday calendar.
/// </summary>
/// <remarks>
/// Reads: agency staff see every facility; an approver sees the facilities they are linked to; a
/// clinician sees the facilities they have an assignment at. Anything else is a 404, not a 403, so
/// the endpoint does not confirm which facilities exist. Writes need <c>FacilityManage</c>.
/// Facilities are deactivated, never deleted (invoices and timesheets point at them).
/// </remarks>
[ScopedLifetime]
public class FacilityService : ServiceBase, IFacilityService
{
    private readonly IFacilityGeocoder _geocoder;

    public FacilityService(IServiceConfiguration serviceConfiguration, IFacilityGeocoder geocoder)
        : base(serviceConfiguration)
    {
        _geocoder = geocoder.ThrowIfArgumentNull();
    }

    public async Task<List<FacilityModel>> List()
    {
        var query = await VisibleFacilities();

        var items = await query
            .OrderBy(x => x.Name)
            .ToListAsync();

        return items.Select(x => x.ToModel()).ToList();
    }

    public async Task<FacilityModel> Get(Guid facilityId)
    {
        var query = await VisibleFacilities();

        var entity = await query
            .FirstOrDefaultAsync(x => x.Id == facilityId)
            .ThrowIfNotFoundAsync(nameof(_context.Facility));

        return entity.ToModel();
    }

    public async Task<FacilityModel> Create(SaveFacilityModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.FacilityManage);

        var entity = new DbEntity.Facility();
        entity.Apply(model);
        await _geocoder.Fill(entity);

        _context.Facility.Add(entity);
        await _context.SaveChangesAsync();

        return entity.ToModel();
    }

    public async Task<FacilityModel> Update(Guid facilityId, SaveFacilityModel model)
    {
        model.Validate();
        var caller = await RequirePermission(PermissionConstants.FacilityManage);

        var entity = await _context.Facility
            .FirstOrDefaultAsync(x => x.Id == facilityId)
            .ThrowIfNotFoundAsync(nameof(_context.Facility));
        var before = AuditSnapshot.Of(entity);

        // Changing the zone or week start re-files nothing: a timesheet is already attached to its
        // week. Existing timesheets keep their week; new ones use the new settings.
        entity.Apply(model);
        await _geocoder.Fill(entity);

        var changes = AuditChange.Diff(before, AuditSnapshot.Of(entity));
        if (changes.Count > 0)
            RecordAudit(caller, AuditEntityKindConstants.Facility, entity.Id, AuditActionConstants.FacilityChanged, $"Changed the settings of {entity.Name}.", changes);

        await _context.SaveChangesAsync();

        return entity.ToModel();
    }

    public async Task<List<FacilityApproverModel>> ListApprovers(Guid facilityId)
    {
        await RequirePermission(PermissionConstants.FacilityView);
        await EnsureExists(facilityId);

        return await _context.FacilityApprover
            .AsNoTracking()
            .Where(x => x.FacilityId == facilityId)
            .OrderBy(x => x.AppUser.DisplayName)
            .Select(x => new FacilityApproverModel
            {
                AppUserId = x.AppUserId,
                DisplayName = x.AppUser.DisplayName,
                Email = x.AppUser.Email,
                IsActive = x.IsActive,
                IsBackup = x.IsBackup,
            })
            .ToListAsync();
    }

    public async Task<List<FacilityApproverModel>> AddApprover(Guid facilityId, AddFacilityApproverModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.FacilityManage);
        await EnsureExists(facilityId);

        var user = await _context.AppUser
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == model.AppUserId)
            .ThrowIfNotFoundAsync(nameof(_context.AppUser));

        if (user.Role != UserRoleConstants.Approver)
            throw new RequestValidationException(nameof(model.AppUserId), "The account does not have the Approver role.");

        var link = await _context.FacilityApprover
            .FirstOrDefaultAsync(x => x.FacilityId == facilityId && x.AppUserId == model.AppUserId);

        if (link is null)
            _context.FacilityApprover.Add(new DbEntity.FacilityApprover { FacilityId = facilityId, AppUserId = model.AppUserId, IsBackup = model.IsBackup });
        else
        {
            link.IsActive = true;
            link.IsBackup = model.IsBackup;
        }

        await _context.SaveChangesAsync();

        return await ListApprovers(facilityId);
    }

    public async Task RemoveApprover(Guid facilityId, Guid appUserId)
    {
        await RequirePermission(PermissionConstants.FacilityManage);

        var link = await _context.FacilityApprover
            .FirstOrDefaultAsync(x => x.FacilityId == facilityId && x.AppUserId == appUserId)
            .ThrowIfNotFoundAsync(nameof(_context.FacilityApprover));

        // Deactivated, not deleted: approval events already point at this person.
        link.IsActive = false;
        await _context.SaveChangesAsync();
    }

    public async Task<List<HolidayModel>> ListHolidays(Guid facilityId)
    {
        var query = await VisibleFacilities();
        if (!await query.AnyAsync(x => x.Id == facilityId))
            throw new EntityNotFoundException(nameof(_context.Facility));

        var items = await _context.Holiday
            .AsNoTracking()
            .Where(x => x.FacilityId == facilityId)
            .OrderBy(x => x.Date)
            .ToListAsync();

        return items.Select(x => x.ToModel()).ToList();
    }

    public async Task<HolidayModel> AddHoliday(Guid facilityId, SaveHolidayModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.FacilityManage);
        await EnsureExists(facilityId);

        var date = model.Date.ToDateOnly();

        if (await _context.Holiday.AnyAsync(x => x.FacilityId == facilityId && x.Date == date))
            throw new EntityExistsException(nameof(_context.Holiday));

        var entity = new DbEntity.Holiday { FacilityId = facilityId, Date = date, Name = model.Name };
        _context.Holiday.Add(entity);
        await _context.SaveChangesAsync();

        return entity.ToModel();
    }

    public async Task RemoveHoliday(Guid facilityId, Guid holidayId)
    {
        await RequirePermission(PermissionConstants.FacilityManage);

        var entity = await _context.Holiday
            .FirstOrDefaultAsync(x => x.Id == holidayId && x.FacilityId == facilityId)
            .ThrowIfNotFoundAsync(nameof(_context.Holiday));

        _context.Holiday.Remove(entity);
        await _context.SaveChangesAsync();
    }

    private async Task EnsureExists(Guid facilityId)
    {
        var exists = await _context.Facility.AnyAsync(x => x.Id == facilityId);
        if (!exists)
            throw new EntityNotFoundException(nameof(_context.Facility));
    }

    /// <summary>The facilities the caller may see (no tracking).</summary>
    private async Task<IQueryable<DbEntity.Facility>> VisibleFacilities()
    {
        var caller = await GetCaller();
        var query = _context.Facility.AsNoTracking();

        if (RolePermissions.Has(caller.Role, PermissionConstants.FacilityView))
            return query;

        var facilityIds = await GetCallerFacilityIds();
        var clinicianId = await GetCallerClinicianId();

        if (clinicianId is not null)
        {
            var own = _context.Assignment
                .Where(x => x.ClinicianId == clinicianId)
                .Select(x => x.FacilityId);
            return query.Where(x => facilityIds.Contains(x.Id) || own.Contains(x.Id));
        }

        return query.Where(x => facilityIds.Contains(x.Id));
    }
}
