using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Audit.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Assignment.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Assignment.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.OvertimeRule.Utilities;
using Nullref.Timesheets.Infrastructure;
using Nullref.Timesheets.Infrastructure.PayEngine;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Assignment.Services;

public interface IAssignmentService
{
    [QueryMethod]
    Task<PaginatedResponseModel<AssignmentModel>> List(AssignmentFilterModel filter);
    [QueryMethod("Find")]
    Task<AssignmentModel> Get(Guid assignmentId);
    [CommandMethod]
    Task<AssignmentModel> Create(SaveAssignmentModel model);
    [CommandMethod]
    Task<AssignmentModel> Update(Guid assignmentId, SaveAssignmentModel model);
    [QueryMethod]
    Task<List<AssignmentRuleChangeModel>> OvertimeHistory(Guid assignmentId);
    [QueryMethod]
    Task<List<AssignmentAccountManagerModel>> AccountManagers();
}

/// <summary>
/// Assignments: a clinician at a facility between two dates, with the overtime rule that applies.
/// </summary>
/// <remarks>
/// Reads are scoped by <see cref="DatabaseService.VisibleAssignments"/> (staff all, a clinician
/// their own, an approver their facilities); an assignment outside the caller's scope is a 404.
/// Writes need <c>AssignmentManage</c>. There is no delete: an assignment that has timesheets is
/// history, and one that has none is set to Completed.
/// </remarks>
[ScopedLifetime]
public class AssignmentService : ServiceBase, IAssignmentService
{
    private readonly IAccountMessenger _messenger;

    public AssignmentService(IServiceConfiguration serviceConfiguration, IAccountMessenger messenger)
        : base(serviceConfiguration)
    {
        _messenger = messenger.ThrowIfArgumentNull();
    }

    public async Task<PaginatedResponseModel<AssignmentModel>> List(AssignmentFilterModel filter)
    {
        filter.Validate();

        var query = (await VisibleAssignments())
            .Include(x => x.Clinician)
            .Include(x => x.Facility)
            .Include(x => x.AccountManager)
            .AsQueryable();

        if (filter.FacilityId is not null)
            query = query.Where(x => x.FacilityId == filter.FacilityId);
        if (filter.ClinicianId is not null)
            query = query.Where(x => x.ClinicianId == filter.ClinicianId);
        if (filter.Status is not null)
            query = query.Where(x => x.Status == filter.Status);

        return await query
            .Mapper(filter, x => x.ToModel())
            .ApplySort()
            .ToPagedModel();
    }

    public async Task<AssignmentModel> Get(Guid assignmentId)
    {
        var entity = await (await VisibleAssignments())
            .Include(x => x.Clinician)
            .Include(x => x.Facility)
            .Include(x => x.AccountManager)
            .FirstOrDefaultAsync(x => x.Id == assignmentId)
            .ThrowIfNotFoundAsync(nameof(_context.Assignment));

        return entity.ToModel();
    }

    public async Task<AssignmentModel> Create(SaveAssignmentModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.AssignmentManage);
        var facility = await ValidateReferences(model);

        var entity = new DbEntity.Assignment();
        entity.Apply(model);

        _context.Assignment.Add(entity);
        await RecordRuleChange(entity, OvertimeRuleConstants.Unknown, model, facility.State);
        await _context.SaveChangesAsync();

        if (entity.Status == AssignmentStatusConstants.Active)
            await _messenger.InviteClinicianIfNeeded(entity.ClinicianId);

        return await Get(entity.Id);
    }

    public async Task<AssignmentModel> Update(Guid assignmentId, SaveAssignmentModel model)
    {
        model.Validate();
        var caller = await RequirePermission(PermissionConstants.AssignmentManage);

        var entity = await _context.Assignment
            .FirstOrDefaultAsync(x => x.Id == assignmentId)
            .ThrowIfNotFoundAsync(nameof(_context.Assignment));

        var before = await Snapshot(entity);
        var hasTimesheets = await _context.Timesheet.AnyAsync(x => x.AssignmentId == assignmentId);

        if (hasTimesheets && (entity.ClinicianId != model.ClinicianId || entity.FacilityId != model.FacilityId))
            throw new RequestValidationException(nameof(model.ClinicianId), "An assignment with timesheets cannot move to another clinician or facility.");

        var ruleChanged = entity.OvertimeRule != model.OvertimeRule;
        if (ruleChanged && string.IsNullOrWhiteSpace(model.OvertimeRuleReason))
            throw new RequestValidationException(nameof(model.OvertimeRuleReason), "Say why the overtime rule is changing. The reason is kept in the assignment's history.");

        var anchor = OvertimeRules.NeedsPeriodAnchor(model.OvertimeRule) ? model.PeriodAnchorDate?.ToDateOnly() : null;
        if (hasTimesheets && !ruleChanged && entity.PeriodAnchorDate != anchor)
            throw new RequestValidationException(nameof(model.PeriodAnchorDate), "The start of the 14-day period cannot change once timesheets exist.");

        var facility = await ValidateReferences(model);
        var previousRule = entity.OvertimeRule;

        var activating = entity.Status != AssignmentStatusConstants.Active && model.Status == AssignmentStatusConstants.Active;

        entity.Apply(model);
        if (ruleChanged)
            await RecordRuleChange(entity, previousRule, model, facility.State);

        // The overtime rule keeps its own history (with the reason); everything else is written here.
        var changes = AuditChange.Diff(before, await Snapshot(entity));
        if (changes.Count > 0)
            RecordAudit(caller, AuditEntityKindConstants.Assignment, entity.Id, AuditActionConstants.AssignmentChanged,
                "Changed the assignment.", changes, entity.Id);

        await _context.SaveChangesAsync();

        // A clinician who has no account yet gets one, with an invitation, when their assignment goes live.
        if (activating)
            await _messenger.InviteClinicianIfNeeded(entity.ClinicianId);

        return await Get(entity.Id);
    }

    private async Task<Dictionary<string, string?>> Snapshot(DbEntity.Assignment entity)
    {
        var manager = entity.AccountManagerUserId is null
            ? null
            : await _context.AppUser.AsNoTracking().Where(x => x.Id == entity.AccountManagerUserId).Select(x => x.DisplayName).FirstOrDefaultAsync();

        return new Dictionary<string, string?>
        {
            ["Start date"] = AuditText.Date(entity.StartDate),
            ["End date"] = AuditText.Date(entity.EndDate),
            ["Status"] = AuditText.Enum(entity.Status),
            ["Title"] = entity.Title,
            ["Account manager"] = manager,
            ["Notes"] = entity.Notes,
        };
    }

    public async Task<List<AssignmentAccountManagerModel>> AccountManagers()
    {
        await RequirePermission(PermissionConstants.AssignmentView);
        return (await _context.AppUser
                .AsNoTracking()
                .Where(x => x.IsActive && (x.Role == UserRoleConstants.AccountManager || x.Role == UserRoleConstants.Admin))
                .OrderBy(x => x.DisplayName)
                .Select(x => new { x.Id, x.DisplayName })
                .ToListAsync())
            .Select(x => new AssignmentAccountManagerModel { UserId = x.Id, Name = x.DisplayName })
            .ToList();
    }

    public async Task<List<AssignmentRuleChangeModel>> OvertimeHistory(Guid assignmentId)
    {
        // Visibility of the assignment decides who may read its history.
        await Get(assignmentId);

        var rows = await _context.AssignmentRuleChange
            .AsNoTracking()
            .Where(x => x.AssignmentId == assignmentId)
            .OrderByDescending(x => x.ChangedTimestamp)
            .ToListAsync();

        return rows.Select(x => new AssignmentRuleChangeModel
        {
            FromRule = x.FromRule,
            ToRule = x.ToRule,
            Reason = x.Reason,
            ChangedByName = x.ChangedByName,
            ChangedUtc = x.ChangedTimestamp.ToLocalDateTime(),
        }).ToList();
    }

    /// <summary>
    /// Writes the history row. A new assignment says whether it kept the facility's state default or overrode it; a change keeps the reason given.
    /// </summary>
    private async Task RecordRuleChange(DbEntity.Assignment entity, OvertimeRuleConstants from, SaveAssignmentModel model, string? state)
    {
        var caller = await GetCaller();
        string reason;
        if (from == OvertimeRuleConstants.Unknown)
        {
            var (defaultRule, _) = await StateOvertimeDefaults.Resolve(_context, state);
            var code = StateOvertimeDefaults.Normalise(state) ?? "this facility's state";
            reason = defaultRule == model.OvertimeRule
                ? $"Facility default for {code}: {OvertimeRules.NameOf(model.OvertimeRule)}."
                : $"Chosen instead of the {code} default ({OvertimeRules.NameOf(defaultRule)}).";
            if (!string.IsNullOrWhiteSpace(model.OvertimeRuleReason))
                reason += " " + model.OvertimeRuleReason;
            if (reason.Length > DbEntity.AssignmentRuleChange.MaxLengthValues.Reason)
                reason = reason[..DbEntity.AssignmentRuleChange.MaxLengthValues.Reason];
        }
        else
        {
            reason = model.OvertimeRuleReason!;
        }

        _context.AssignmentRuleChange.Add(new DbEntity.AssignmentRuleChange
        {
            AssignmentId = entity.Id,
            FromRule = from,
            ToRule = model.OvertimeRule,
            Reason = reason,
            ChangedByUserId = caller.Id,
            ChangedByName = caller.DisplayName,
            ChangedTimestamp = _dateService.CurrentDate,
        });
    }

    private async Task<DbEntity.Facility> ValidateReferences(SaveAssignmentModel model)
    {
        var clinician = await _context.Clinician
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == model.ClinicianId);
        if (clinician is null || !clinician.IsActive)
            throw new RequestValidationException(nameof(model.ClinicianId), "The clinician does not exist or is inactive.");

        var facility = await _context.Facility
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == model.FacilityId);
        if (facility is null || !facility.IsActive)
            throw new RequestValidationException(nameof(model.FacilityId), "The facility does not exist or is inactive.");

        if (model.AccountManagerUserId is { } managerId)
        {
            var manager = await _context.AppUser.AsNoTracking().FirstOrDefaultAsync(x => x.Id == managerId);
            if (manager is null || !manager.IsActive || manager.Role is not (UserRoleConstants.AccountManager or UserRoleConstants.Admin))
                throw new RequestValidationException(nameof(model.AccountManagerUserId), "The account manager must be an active account manager or administrator.");
        }

        // The 8/80 period is two facility weeks, so it has to start on the first day of one.
        if (OvertimeRules.NeedsPeriodAnchor(model.OvertimeRule) && model.PeriodAnchorDate is { } anchor
            && FacilityCalendar.WeekStartOf(anchor, facility.WeekStartDay) != anchor)
            throw new RequestValidationException(nameof(model.PeriodAnchorDate), $"The 14-day period must start on the first day of the facility's week ({facility.WeekStartDay}).");

        return facility;
    }
}
