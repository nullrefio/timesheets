using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Audit.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.User.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.User.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.User.Services;

public interface IUserService
{
    [QueryMethod]
    Task<PaginatedResponseModel<UserModel>> List(UserQueryModel query);
    [CommandMethod]
    Task<UserModel> Create(CreateUserModel model);
    [CommandMethod]
    Task<UserModel> Update(Guid userId, UpdateUserModel model);
    [CommandMethod]
    Task<UserModel> ResendInvite(Guid userId);
    [CommandMethod]
    Task<UserModel> RevokeInvite(Guid userId);
    [CommandMethod]
    Task<UserModel> SendPasswordReset(Guid userId);
    [CommandMethod]
    Task<UserModel> Unlock(Guid userId);
}

/// <summary>
/// Account administration (<c>UserView</c> / <c>UserManage</c>, Admin only). There is no delete: a
/// disabled account stays so that everything it recorded or approved stays attributed.
/// </summary>
/// <remarks>
/// <para>An Admin cannot disable or demote their own account, so the system cannot be left without one.</para>
/// <para>
/// A new account is invited by default: it is created with no password and emailed a link to choose one. Changing an account's password,
/// role or active flag changes its security stamp, which ends every session it had.
/// </para>
/// </remarks>
[ScopedLifetime]
public class UserService : ServiceBase, IUserService
{
    private readonly IAccountMessenger _messenger;

    public UserService(IServiceConfiguration serviceConfiguration, IAccountMessenger messenger)
        : base(serviceConfiguration)
    {
        _messenger = messenger.ThrowIfArgumentNull();
    }

    public async Task<PaginatedResponseModel<UserModel>> List(UserQueryModel query)
    {
        query.Validate();
        await RequirePermission(PermissionConstants.UserView);

        var now = _dateService.CurrentDate;
        var approverFacilities = new Dictionary<Guid, List<Guid>>();

        return await _context.AppUser
            .AsNoTracking()
            .WhereNotNull(query.Role, v => x => x.Role == v)
            .WhereNotNull(query.Status, v => x =>
                v == UserStatusConstants.Deactivated ? !x.IsActive
                : v == UserStatusConstants.Invited ? x.IsActive && x.PasswordHash == string.Empty
                : v == UserStatusConstants.Locked ? x.IsActive && x.PasswordHash != string.Empty && x.LockedUntilTimestamp > now
                : x.IsActive && x.PasswordHash != string.Empty && (x.LockedUntilTimestamp == null || x.LockedUntilTimestamp <= now))
            .WhereContainsCi(_context.Database.IsRelational(), query.Search, x => x.DisplayName, x => x.Email)
            .Mapper(query, async items =>
                {
                    // The approver facilities for just this page, in one query.
                    var ids = items.Select(x => x.Id).ToList();
                    var rows = await _context.FacilityApprover.AsNoTracking()
                        .Where(x => x.IsActive && ids.Contains(x.AppUserId))
                        .Select(x => new { x.AppUserId, x.FacilityId })
                        .ToListAsync();
                    foreach (var group in rows.GroupBy(x => x.AppUserId))
                        approverFacilities[group.Key] = group.Select(x => x.FacilityId).ToList();
                },
                x => x.ToModel(now, approverFacilities.GetValueOrDefault(x.Id) ?? []))
            .ApplySort()
            .ToPagedModel();
    }

    public async Task<UserModel> Create(CreateUserModel model)
    {
        model.Validate();
        var caller = await RequirePermission(PermissionConstants.UserManage);

        if (await _context.AppUser.AnyAsync(x => x.Email == model.Email))
            throw new EntityExistsException(nameof(_context.AppUser));

        var hasPassword = !string.IsNullOrEmpty(model.Password);
        var entity = new DbEntity.AppUser
        {
            Email = model.Email,
            DisplayName = model.DisplayName,
            Role = model.Role,
            PasswordHash = hasPassword ? PasswordHasher.Hash(model.Password!) : string.Empty,
        };

        _context.AppUser.Add(entity);
        RecordAudit(caller, AuditEntityKindConstants.User, entity.Id, AuditActionConstants.UserCreated,
            $"Added the account for {entity.DisplayName} ({AuditText.Enum(entity.Role)}).", AuditChange.Created(Snapshot(entity)));
        await _context.SaveChangesAsync();

        if (!hasPassword && model.SendInvite)
            await _messenger.SendInvite(entity);

        return await Load(entity.Id);
    }

    public async Task<UserModel> Update(Guid userId, UpdateUserModel model)
    {
        model.Validate();
        var caller = await RequirePermission(PermissionConstants.UserManage);

        var entity = await _context.AppUser
            .FirstOrDefaultAsync(x => x.Id == userId)
            .ThrowIfNotFoundAsync(nameof(_context.AppUser));

        if (entity.Id == caller.Id && (!model.IsActive || model.Role != caller.Role))
            throw new RequestValidationException(nameof(model.Role), "You cannot disable or change the role of your own account.");

        var before = Snapshot(entity);
        var endsSessions = entity.Role != model.Role || entity.IsActive != model.IsActive || model.NewPassword is not null;

        entity.DisplayName = model.DisplayName;
        entity.Role = model.Role;
        entity.IsActive = model.IsActive;
        if (model.NewPassword is not null)
        {
            entity.PasswordHash = PasswordHasher.Hash(model.NewPassword);
            entity.FailedLoginCount = 0;
            entity.LockedUntilTimestamp = null;
        }

        if (endsSessions)
            entity.SecurityStamp = Guid.NewGuid().ToString("N");

        var changes = AuditChange.Diff(before, Snapshot(entity));
        if (model.NewPassword is not null)
            changes.Add(new AuditChange("Password", null, "changed"));
        if (changes.Count > 0)
            RecordAudit(caller, AuditEntityKindConstants.User, entity.Id, AuditActionConstants.UserChanged,
                $"Changed the account of {entity.DisplayName}.", changes);

        await _context.SaveChangesAsync();

        return await Load(entity.Id);
    }

    public async Task<UserModel> ResendInvite(Guid userId)
    {
        var caller = await RequirePermission(PermissionConstants.UserManage);
        var entity = await FindForUpdate(userId);

        if (entity.PasswordHash != string.Empty)
            throw new RequestValidationException(nameof(userId), "This account has already chosen a password.");
        if (!entity.IsActive)
            throw new RequestValidationException(nameof(userId), "This account is deactivated. Reactivate it first.");

        await _messenger.SendInvite(entity);
        RecordAudit(caller, AuditEntityKindConstants.User, entity.Id, AuditActionConstants.UserSecurityAction, $"Sent the invitation again to {entity.DisplayName}.");
        await _context.SaveChangesAsync();
        return await Load(entity.Id);
    }

    public async Task<UserModel> RevokeInvite(Guid userId)
    {
        var caller = await RequirePermission(PermissionConstants.UserManage);
        var entity = await FindForUpdate(userId);

        if (entity.PasswordHash != string.Empty)
            throw new RequestValidationException(nameof(userId), "This account has already chosen a password.");

        var now = _dateService.CurrentDate;
        var open = await _context.UserToken.Where(x => x.AppUserId == entity.Id && x.UsedTimestamp == null).ToListAsync();
        foreach (var item in open)
            item.UsedTimestamp = now;

        entity.IsActive = false;
        entity.SecurityStamp = Guid.NewGuid().ToString("N");
        RecordAudit(caller, AuditEntityKindConstants.User, entity.Id, AuditActionConstants.UserSecurityAction,
            $"Withdrew the invitation to {entity.DisplayName} and deactivated the account.", [new AuditChange("Active", "yes", "no")]);
        await _context.SaveChangesAsync();

        return await Load(entity.Id);
    }

    public async Task<UserModel> SendPasswordReset(Guid userId)
    {
        var caller = await RequirePermission(PermissionConstants.UserManage);
        var entity = await FindForUpdate(userId);

        if (!entity.IsActive)
            throw new RequestValidationException(nameof(userId), "This account is deactivated. Reactivate it first.");

        await _messenger.SendPasswordReset(entity);
        RecordAudit(caller, AuditEntityKindConstants.User, entity.Id, AuditActionConstants.UserSecurityAction, $"Sent a password reset to {entity.DisplayName}.");
        await _context.SaveChangesAsync();
        return await Load(entity.Id);
    }

    public async Task<UserModel> Unlock(Guid userId)
    {
        var caller = await RequirePermission(PermissionConstants.UserManage);
        var entity = await FindForUpdate(userId);

        entity.FailedLoginCount = 0;
        entity.LockedUntilTimestamp = null;
        RecordAudit(caller, AuditEntityKindConstants.User, entity.Id, AuditActionConstants.UserSecurityAction, $"Unlocked the account of {entity.DisplayName}.");
        await _context.SaveChangesAsync();

        return await Load(entity.Id);
    }

    private static Dictionary<string, string?> Snapshot(DbEntity.AppUser user) => new()
    {
        ["Name"] = user.DisplayName,
        ["Email"] = user.Email,
        ["Role"] = AuditText.Enum(user.Role),
        ["Active"] = AuditText.YesNo(user.IsActive),
    };

    private Task<DbEntity.AppUser> FindForUpdate(Guid userId)
        => _context.AppUser.FirstOrDefaultAsync(x => x.Id == userId).ThrowIfNotFoundAsync(nameof(_context.AppUser));

    private async Task<UserModel> Load(Guid userId)
    {
        var entity = await _context.AppUser.AsNoTracking().FirstAsync(x => x.Id == userId);
        var facilities = await _context.FacilityApprover
            .AsNoTracking()
            .Where(x => x.AppUserId == userId && x.IsActive)
            .Select(x => x.FacilityId)
            .ToListAsync();

        return entity.ToModel(_dateService.CurrentDate, facilities);
    }

    /// <summary>Where the account is in its life, from the account itself.</summary>
}
