using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Delegation.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Delegation.Services;

public interface IDelegationService
{
    /// <summary>The caller's hand-overs (from them or to them) that have not ended.</summary>
    [QueryMethod]
    Task<List<DelegationModel>> List();
    /// <summary>The other active approvers the caller could hand over to.</summary>
    [QueryMethod]
    Task<List<DelegateCandidateModel>> ListCandidates();
    [CommandMethod]
    Task<DelegationModel> Create(CreateDelegationModel model);
    [CommandMethod]
    Task Delete(Guid delegationId);
}

/// <summary>
/// "Out of office" for approvers. For the dates chosen the stand-in is asked about the approver's timesheets as well and can decide them
/// (<see cref="Approval.Utilities.ApproverScope"/>); the approver can still decide too. Only an Approver sets or removes their own.
/// </summary>
[ScopedLifetime]
public class DelegationService : ServiceBase, IDelegationService
{
    public DelegationService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    private LocalDate TodayLocal => _dateService.CurrentDate.ToLocalDate();

    public async Task<List<DelegationModel>> List()
    {
        var caller = await RequirePermission(PermissionConstants.TimesheetApprove);
        var today = DateOnly.FromDateTime(_dateService.CurrentDate);

        var items = await _context.ApproverDelegation
            .AsNoTracking()
            .Where(x => (x.FromUserId == caller.Id || x.ToUserId == caller.Id) && x.EndDate >= today)
            .OrderBy(x => x.StartDate).ThenBy(x => x.FromUser.DisplayName)
            .Select(x => new
            {
                x.Id, x.FromUserId, FromName = x.FromUser.DisplayName, x.ToUserId, ToName = x.ToUser.DisplayName,
                x.FacilityId, FacilityName = x.Facility == null ? null : x.Facility.Name, x.StartDate, x.EndDate,
            })
            .ToListAsync();

        return items.Select(x => new DelegationModel
        {
            DelegationId = x.Id,
            FromUserId = x.FromUserId,
            FromName = x.FromName,
            ToUserId = x.ToUserId,
            ToName = x.ToName,
            FacilityId = x.FacilityId,
            FacilityName = x.FacilityName,
            StartDate = LocalDate.FromDateOnly(x.StartDate),
            EndDate = LocalDate.FromDateOnly(x.EndDate),
            IsInEffect = x.StartDate <= today && x.EndDate >= today,
            IsMine = x.FromUserId == caller.Id,
        }).ToList();
    }

    public async Task<List<DelegateCandidateModel>> ListCandidates()
    {
        var caller = await RequireApprover();

        return await _context.AppUser
            .AsNoTracking()
            .Where(x => x.IsActive && x.Role == UserRoleConstants.Approver && x.Id != caller.Id)
            .OrderBy(x => x.DisplayName)
            .Select(x => new DelegateCandidateModel { AppUserId = x.Id, DisplayName = x.DisplayName })
            .ToListAsync();
    }

    public async Task<DelegationModel> Create(CreateDelegationModel model)
    {
        model.Validate();
        var caller = await RequireApprover();

        if (model.EndDate < TodayLocal)
            throw new RequestValidationException(nameof(model.EndDate), "The last day is already in the past.");

        if (model.ToUserId == caller.Id)
            throw new RequestValidationException(nameof(model.ToUserId), "Choose someone other than yourself.");

        var target = await _context.AppUser.AsNoTracking().FirstOrDefaultAsync(x => x.Id == model.ToUserId && x.IsActive && x.Role == UserRoleConstants.Approver);
        if (target is null)
            throw new RequestValidationException(nameof(model.ToUserId), "Choose an active approver account.");

        if (model.FacilityId is { } facilityId
            && !await _context.FacilityApprover.AnyAsync(x => x.AppUserId == caller.Id && x.FacilityId == facilityId && x.IsActive))
            throw new RequestValidationException(nameof(model.FacilityId), "You are not an approver for that facility.");

        var start = model.StartDate.ToDateOnly();
        var end = model.EndDate.ToDateOnly();
        var duplicate = await _context.ApproverDelegation.AnyAsync(x =>
            x.FromUserId == caller.Id && x.ToUserId == model.ToUserId && x.FacilityId == model.FacilityId && x.StartDate <= end && x.EndDate >= start);
        if (duplicate)
            throw new RequestValidationException(nameof(model.StartDate), "You already handed over to that person for dates that overlap these.");

        var entity = new DbEntity.ApproverDelegation
        {
            FromUserId = caller.Id,
            ToUserId = model.ToUserId,
            FacilityId = model.FacilityId,
            StartDate = start,
            EndDate = end,
        };
        _context.ApproverDelegation.Add(entity);
        await _context.SaveChangesAsync();

        return (await List()).First(x => x.DelegationId == entity.Id);
    }

    public async Task Delete(Guid delegationId)
    {
        var caller = await RequireApprover();

        var entity = await _context.ApproverDelegation
            .FirstOrDefaultAsync(x => x.Id == delegationId && x.FromUserId == caller.Id)
            .ThrowIfNotFoundAsync(nameof(_context.ApproverDelegation));

        _context.ApproverDelegation.Remove(entity);
        await _context.SaveChangesAsync();
    }

    private async Task<DbEntity.AppUser> RequireApprover()
    {
        var caller = await RequirePermission(PermissionConstants.TimesheetApprove);
        if (caller.Role != UserRoleConstants.Approver)
            throw new ForbiddenException();

        return caller;
    }
}
