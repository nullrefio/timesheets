using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Utilities;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Utilities;
using Nullref.Timesheets.Infrastructure;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Services;

public interface ICredentialService
{
    [QueryMethod]
    Task<List<CredentialTypeModel>> ListTypes();
    [CommandMethod]
    Task<CredentialTypeModel> CreateType(SaveCredentialTypeModel model);
    [CommandMethod]
    Task<CredentialTypeModel> UpdateType(Guid credentialTypeId, SaveCredentialTypeModel model);

    [QueryMethod]
    Task<List<CredentialModel>> ListForClinician(Guid clinicianId);
    [QueryMethod]
    Task<PaginatedResponseModel<CredentialModel>> ListExpiring(CredentialExpiringQueryModel query);
    [CommandMethod]
    Task<CredentialModel> Add(Guid clinicianId, SaveCredentialModel model);
    [CommandMethod]
    Task<CredentialModel> Update(Guid credentialId, SaveCredentialModel model);
    [CommandMethod]
    Task Delete(Guid credentialId);
    [CommandMethod]
    Task<CredentialModel> Verify(Guid credentialId);
    [CommandMethod]
    Task<CredentialModel> AddDocument(Guid credentialId, AddCredentialDocumentModel model);
    [QueryMethod]
    Task<CredentialDocumentModel> GetDocument(Guid credentialId);

    [QueryMethod]
    Task<CredentialRequirementsModel> GetFacilityRequirements(Guid facilityId);
    [CommandMethod]
    Task<CredentialRequirementsModel> SaveFacilityRequirements(Guid facilityId, SaveCredentialRequirementsModel model);
    [QueryMethod]
    Task<CredentialRequirementsModel> GetAssignmentRequirements(Guid assignmentId);
    [CommandMethod]
    Task<CredentialRequirementsModel> SaveAssignmentRequirements(Guid assignmentId, SaveCredentialRequirementsModel model);

    [CommandMethod]
    Task<List<CredentialIssueModel>> OverrideGate(Guid timesheetId, SaveCredentialGateOverrideModel model);
}

/// <summary>
/// Credentials and the gate that depends on them (PLAN.md Step 38). Staff with <c>ClinicianManage</c> keep a clinician's credentials and verify
/// the document; a clinician keeps their own (unverified until staff check it). A facility, and an assignment, require credential types; a timesheet with
/// a shift on a day a required credential did not cover cannot be submitted when the facility blocks, until staff with <c>CredentialOverride</c> record a reason.
/// </summary>
[ScopedLifetime]
public class CredentialService : ServiceBase, ICredentialService
{
    public CredentialService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    // ---- types ----

    public async Task<List<CredentialTypeModel>> ListTypes()
    {
        var caller = await GetCaller();
        if (!RolePermissions.Has(caller.Role, PermissionConstants.ClinicianView) && !RolePermissions.Has(caller.Role, PermissionConstants.TimesheetRecord))
            throw new ForbiddenException();

        var items = await _context.CredentialType.AsNoTracking().OrderBy(x => x.Name).ToListAsync();
        return items.Select(x => x.ToModel()).ToList();
    }

    public async Task<CredentialTypeModel> CreateType(SaveCredentialTypeModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.ClinicianManage);
        await EnsureNameFree(null, model.Name);

        var entity = new DbEntity.CredentialType { Name = model.Name, RequiresState = model.RequiresState, IsActive = model.IsActive };
        _context.CredentialType.Add(entity);
        await _context.SaveChangesAsync();
        return entity.ToModel();
    }

    public async Task<CredentialTypeModel> UpdateType(Guid credentialTypeId, SaveCredentialTypeModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.ClinicianManage);

        var entity = await _context.CredentialType.FirstOrDefaultAsync(x => x.Id == credentialTypeId)
            .ThrowIfNotFoundAsync(nameof(_context.CredentialType));
        await EnsureNameFree(entity.Id, model.Name);

        entity.Name = model.Name;
        entity.RequiresState = model.RequiresState;
        entity.IsActive = model.IsActive;
        await _context.SaveChangesAsync();
        return entity.ToModel();
    }

    private async Task EnsureNameFree(Guid? ownId, string name)
    {
        var taken = await _context.CredentialType.AnyAsync(x => x.Id != ownId && x.Name.ToLower() == name.ToLower());
        if (taken)
            throw new RequestValidationException(nameof(SaveCredentialTypeModel.Name), "There is already a credential type with that name.");
    }

    // ---- a clinician's credentials ----

    public async Task<List<CredentialModel>> ListForClinician(Guid clinicianId)
    {
        await RequireClinicianAccess(clinicianId, write: false);
        return await Load(_context.ClinicianCredential.AsNoTracking().Where(x => x.ClinicianId == clinicianId));
    }

    public async Task<PaginatedResponseModel<CredentialModel>> ListExpiring(CredentialExpiringQueryModel query)
    {
        query.Validate();
        await RequirePermission(PermissionConstants.ClinicianView);

        var cutoff = Today().AddDays(query.Days);
        var expiring = _context.ClinicianCredential.AsNoTracking()
            .Where(x => x.ExpiresDate != null && x.ExpiresDate <= cutoff && x.Clinician.IsActive && x.CredentialType.IsActive);

        return await expiring
            .Include(x => x.Clinician)
            .Include(x => x.CredentialType)
            .Mapper(query, x => x.ToModel(Today()))
            .ApplySort()
            .ToPagedModel();
    }

    public async Task<CredentialModel> Add(Guid clinicianId, SaveCredentialModel model)
    {
        model.Validate();
        await RequireClinicianAccess(clinicianId, write: true);
        var type = await ValidateType(model);

        var entity = new DbEntity.ClinicianCredential { ClinicianId = clinicianId };
        Apply(entity, model, type);
        _context.ClinicianCredential.Add(entity);
        await _context.SaveChangesAsync();
        return await One(entity.Id);
    }

    public async Task<CredentialModel> Update(Guid credentialId, SaveCredentialModel model)
    {
        model.Validate();
        var entity = await Find(credentialId);
        var staff = await RequireClinicianAccess(entity.ClinicianId, write: true);
        var type = await ValidateType(model);

        // A change to what was verified has to be checked again, unless staff made it.
        var changed = entity.CredentialTypeId != model.CredentialTypeId || entity.ExpiresDate != model.ExpiresDate?.ToDateOnly()
            || entity.Number != BlankToNull(model.Number) || entity.State != StateFor(model, type);
        Apply(entity, model, type);
        if (changed && !staff)
            ClearVerification(entity);

        await _context.SaveChangesAsync();
        return await One(entity.Id);
    }

    public async Task Delete(Guid credentialId)
    {
        var entity = await Find(credentialId);
        var staff = await RequireClinicianAccess(entity.ClinicianId, write: true);
        if (!staff && entity.VerifiedTimestamp is not null)
            throw new ForbiddenException();

        _context.ClinicianCredential.Remove(entity);
        await _context.SaveChangesAsync();
    }

    public async Task<CredentialModel> Verify(Guid credentialId)
    {
        var caller = await RequirePermission(PermissionConstants.ClinicianManage);
        var entity = await Find(credentialId);

        if (entity.Content is null)
            throw new RequestValidationException(nameof(credentialId), "Upload the credential's document before it is verified.");

        entity.VerifiedByUserId = caller.Id;
        entity.VerifiedByName = caller.DisplayName;
        entity.VerifiedTimestamp = _dateService.CurrentDate;
        await _context.SaveChangesAsync();
        return await One(entity.Id);
    }

    public async Task<CredentialModel> AddDocument(Guid credentialId, AddCredentialDocumentModel model)
    {
        model.Validate();
        var entity = await Find(credentialId);
        var staff = await RequireClinicianAccess(entity.ClinicianId, write: true);

        var type = ReceiptFiles.SniffReceiptType(model.Content)
            ?? throw new RequestValidationException(nameof(model.Content), "A credential document must be a PDF, JPEG or PNG file.");
        if (!string.Equals(type, model.ContentType, StringComparison.OrdinalIgnoreCase))
            throw new RequestValidationException(nameof(model.ContentType), "The file is not of the type it was declared as.");

        var name = ReceiptFiles.SafeFileName(model.FileName);
        entity.FileName = name.Length > DbEntity.ClinicianCredential.MaxLengthValues.FileName ? name[..DbEntity.ClinicianCredential.MaxLengthValues.FileName] : name;
        entity.ContentType = type;
        entity.SizeBytes = model.Content.Length;
        entity.Content = model.Content;
        if (!staff)
            ClearVerification(entity);

        await _context.SaveChangesAsync();
        return await One(entity.Id);
    }

    public async Task<CredentialDocumentModel> GetDocument(Guid credentialId)
    {
        var entity = await _context.ClinicianCredential.AsNoTracking().FirstOrDefaultAsync(x => x.Id == credentialId)
            .ThrowIfNotFoundAsync(nameof(_context.ClinicianCredential));
        await RequireClinicianAccess(entity.ClinicianId, write: false);

        if (entity.Content is null)
            throw new EntityNotFoundException(nameof(_context.ClinicianCredential));

        return new CredentialDocumentModel { FileName = entity.FileName!, ContentType = entity.ContentType!, Content = entity.Content };
    }

    // ---- requirements ----

    public async Task<CredentialRequirementsModel> GetFacilityRequirements(Guid facilityId)
    {
        await RequirePermission(PermissionConstants.FacilityView);
        await EnsureFacility(facilityId);
        return await LoadRequirements(facilityId, null);
    }

    public async Task<CredentialRequirementsModel> SaveFacilityRequirements(Guid facilityId, SaveCredentialRequirementsModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.FacilityManage);
        await EnsureFacility(facilityId);
        await ReplaceRequirements(x => x.FacilityId == facilityId, model, id => new DbEntity.CredentialRequirement { FacilityId = facilityId, CredentialTypeId = id });
        if (model.CredentialGate is { } gate)
        {
            var facility = await _context.Facility.FirstAsync(x => x.Id == facilityId);
            facility.CredentialGate = gate;
            await _context.SaveChangesAsync();
        }

        return await LoadRequirements(facilityId, null);
    }

    public async Task<CredentialRequirementsModel> GetAssignmentRequirements(Guid assignmentId)
    {
        await RequirePermission(PermissionConstants.AssignmentView);
        var facilityId = await AssignmentFacility(assignmentId);
        return await LoadRequirements(facilityId, assignmentId);
    }

    public async Task<CredentialRequirementsModel> SaveAssignmentRequirements(Guid assignmentId, SaveCredentialRequirementsModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.AssignmentManage);
        var facilityId = await AssignmentFacility(assignmentId);
        if (model.CredentialGate is not null)
            throw new RequestValidationException(nameof(model.CredentialGate), "The gate is set on the facility, not on an assignment.");
        await ReplaceRequirements(x => x.AssignmentId == assignmentId, model, id => new DbEntity.CredentialRequirement { AssignmentId = assignmentId, CredentialTypeId = id });
        return await LoadRequirements(facilityId, assignmentId);
    }

    // ---- the override ----

    public async Task<List<CredentialIssueModel>> OverrideGate(Guid timesheetId, SaveCredentialGateOverrideModel model)
    {
        model.Validate();
        var caller = await RequirePermission(PermissionConstants.CredentialOverride);

        var timesheet = await _context.Timesheet
            .Include(x => x.ShiftEntryList)
            .Include(x => x.Assignment).ThenInclude(x => x.Facility)
            .FirstOrDefaultAsync(x => x.Id == timesheetId)
            .ThrowIfNotFoundAsync(nameof(_context.Timesheet));

        if (!timesheet.Status.IsEditable())
            throw new RequestValidationException(nameof(timesheetId), "Only a draft or rejected timesheet can be cleared to submit.");

        var gaps = await CredentialChecks.Gaps(_context, timesheet);
        if (gaps.Count == 0)
            throw new RequestValidationException(nameof(timesheetId), "No required credential is missing or expired on this timesheet, so there is nothing to override.");

        var names = string.Join(", ", gaps.Select(x => x.Name));
        if (names.Length > 190)
            names = names[..190];

        _context.ApprovalEvent.Add(new DbEntity.ApprovalEvent
        {
            TimesheetId = timesheet.Id,
            EventType = ApprovalEventTypeConstants.CredentialOverride,
            OccurredTimestamp = _dateService.CurrentDate,
            ActorUserId = caller.Id,
            ActorName = caller.DisplayName,
            Reason = $"Credential gate overridden ({names}): {model.Reason}",
        });
        await _context.SaveChangesAsync();

        return gaps.Select(ToIssue).ToList();
    }

    /// <summary>The gaps as the API shows them.</summary>
    public static CredentialIssueModel ToIssue(CredentialGap gap) => new()
    {
        CredentialTypeId = gap.TypeId,
        CredentialType = gap.Name,
        Date = LocalDate.FromDateOnly(gap.Date),
        Kind = gap.Kind,
        Message = gap.Message,
    };

    // ---- helpers ----

    private DateOnly Today() => DateOnly.FromDateTime(_dateService.CurrentDate);

    private static string? BlankToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? StateFor(SaveCredentialModel model, DbEntity.CredentialType type)
        => type.RequiresState ? BlankToNull(model.State)?.ToUpperInvariant() : null;

    private static void ClearVerification(DbEntity.ClinicianCredential entity)
    {
        entity.VerifiedByUserId = null;
        entity.VerifiedByName = null;
        entity.VerifiedTimestamp = null;
    }

    private static void Apply(DbEntity.ClinicianCredential entity, SaveCredentialModel model, DbEntity.CredentialType type)
    {
        var expiresChanged = entity.ExpiresDate != model.ExpiresDate?.ToDateOnly();
        entity.CredentialTypeId = type.Id;
        entity.State = StateFor(model, type);
        entity.Number = BlankToNull(model.Number);
        entity.IssuedDate = model.IssuedDate?.ToDateOnly();
        entity.ExpiresDate = model.ExpiresDate?.ToDateOnly();
        if (expiresChanged)
            entity.RemindedAt = null;
    }

    private async Task<DbEntity.CredentialType> ValidateType(SaveCredentialModel model)
    {
        var type = await _context.CredentialType.AsNoTracking().FirstOrDefaultAsync(x => x.Id == model.CredentialTypeId)
            .ThrowIfNotFoundAsync(nameof(_context.CredentialType));
        if (!type.IsActive)
            throw new RequestValidationException(nameof(model.CredentialTypeId), "That credential type is no longer in use.");
        if (type.RequiresState && BlankToNull(model.State) is not { Length: 2 })
            throw new RequestValidationException(nameof(model.State), $"{type.Name} is issued by a state; enter the two-letter state.");
        return type;
    }

    private async Task<DbEntity.ClinicianCredential> Find(Guid credentialId)
        => await _context.ClinicianCredential.FirstOrDefaultAsync(x => x.Id == credentialId)
            .ThrowIfNotFoundAsync(nameof(_context.ClinicianCredential));

    /// <summary>Staff with the permission, or the clinician themself. Returns true for staff. 404 for a clinician who is not the caller (no hint that the record exists).</summary>
    private async Task<bool> RequireClinicianAccess(Guid clinicianId, bool write)
    {
        var caller = await GetCaller();
        if (caller.Role == UserRoleConstants.Clinician)
        {
            var own = await GetCallerClinicianId();
            if (own != clinicianId)
                throw new EntityNotFoundException(nameof(_context.Clinician));
            return false;
        }

        await RequirePermission(write ? PermissionConstants.ClinicianManage : PermissionConstants.ClinicianView);
        if (!await _context.Clinician.AnyAsync(x => x.Id == clinicianId))
            throw new EntityNotFoundException(nameof(_context.Clinician));
        return true;
    }

    private async Task<CredentialModel> One(Guid credentialId)
        => (await Load(_context.ClinicianCredential.AsNoTracking().Where(x => x.Id == credentialId))).First();

    /// <summary>Soonest expiry first.</summary>
    private async Task<List<CredentialModel>> Load(IQueryable<DbEntity.ClinicianCredential> query)
    {
        var today = Today();
        var rows = await query
            .Include(x => x.Clinician)
            .Include(x => x.CredentialType)
            .OrderBy(x => x.ExpiresDate == null).ThenBy(x => x.ExpiresDate).ThenBy(x => x.CredentialType.Name).ThenBy(x => x.Id)
            .ToListAsync();
        return rows.Select(x => x.ToModel(today)).ToList();
    }

    private async Task EnsureFacility(Guid facilityId)
    {
        if (!await _context.Facility.AnyAsync(x => x.Id == facilityId))
            throw new EntityNotFoundException(nameof(_context.Facility));
    }

    private async Task<Guid> AssignmentFacility(Guid assignmentId)
        => await _context.Assignment.AsNoTracking().Where(x => x.Id == assignmentId).Select(x => (Guid?)x.FacilityId).FirstOrDefaultAsync()
            ?? throw new EntityNotFoundException(nameof(_context.Assignment));

    private async Task ReplaceRequirements(
        System.Linq.Expressions.Expression<Func<DbEntity.CredentialRequirement, bool>> scope,
        SaveCredentialRequirementsModel model,
        Func<Guid, DbEntity.CredentialRequirement> create)
    {
        var wanted = model.CredentialTypeIds.Distinct().ToList();
        var known = await _context.CredentialType.Where(x => wanted.Contains(x.Id)).Select(x => x.Id).ToListAsync();
        if (known.Count != wanted.Count)
            throw new RequestValidationException(nameof(model.CredentialTypeIds), "One of the credential types does not exist.");

        var existing = await _context.CredentialRequirement.Where(scope).ToListAsync();
        _context.CredentialRequirement.RemoveRange(existing.Where(x => !wanted.Contains(x.CredentialTypeId)));
        foreach (var id in wanted.Where(id => existing.All(x => x.CredentialTypeId != id)))
            _context.CredentialRequirement.Add(create(id));
        await _context.SaveChangesAsync();
    }

    private async Task<CredentialRequirementsModel> LoadRequirements(Guid facilityId, Guid? assignmentId)
    {
        var facilityTypes = await _context.CredentialRequirement.AsNoTracking()
            .Where(x => x.FacilityId == facilityId).Select(x => x.CredentialType).OrderBy(x => x.Name).ToListAsync();

        if (assignmentId is null)
        {
            var gate = await _context.Facility.AsNoTracking().Where(x => x.Id == facilityId).Select(x => x.CredentialGate).FirstAsync();
            return new CredentialRequirementsModel { Required = facilityTypes.Select(x => x.ToModel()).ToList(), CredentialGate = gate };
        }

        var own = await _context.CredentialRequirement.AsNoTracking()
            .Where(x => x.AssignmentId == assignmentId).Select(x => x.CredentialType).OrderBy(x => x.Name).ToListAsync();
        return new CredentialRequirementsModel { Required = own.Select(x => x.ToModel()).ToList(), Inherited = facilityTypes.Select(x => x.ToModel()).ToList() };
    }
}
