using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Templates;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayCalculation.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;

public interface IApprovalService
{
    [QueryMethod]
    Task<List<ApprovalEventModel>> ListEvents(Guid timesheetId);
    [CommandMethod]
    Task<TimesheetModel> Approve(Guid timesheetId, ApproveTimesheetModel model);
    [CommandMethod]
    Task<ApproveManyResultModel> ApproveMany(ApproveManyModel model);
    [CommandMethod]
    Task<TimesheetModel> Reject(Guid timesheetId, RejectModel model);
    [CommandMethod]
    Task<TimesheetModel> Remind(Guid timesheetId);
}

/// <summary>
/// Approving or rejecting a submitted timesheet from a signed-in session.
/// </summary>
/// <remarks>
/// Needs <c>TimesheetApprove</c>. A facility approver may decide only timesheets at their own facilities;
/// agency staff with the permission (Admin, AccountManager) may decide any, for example when an approver
/// phones the decision in. Either way the event records who decided. The emailed-link path is
/// <see cref="ApprovalLinkService"/>; both share <see cref="ApprovalRules"/>.
/// </remarks>
[ScopedLifetime]
public class ApprovalService : ServiceBase, IApprovalService
{
    private readonly INotificationService _notificationService;
    private readonly ITimesheetService _timesheetService;
    private readonly IPayCalculationService _payCalculationService;
    private readonly IApprovalRequester _approvalRequester;
    private readonly ApprovalLinkSettings _settings;

    public ApprovalService(
        IServiceConfiguration serviceConfiguration, INotificationService notificationService,
        ITimesheetService timesheetService, IPayCalculationService payCalculationService,
        IApprovalRequester approvalRequester, ApprovalLinkSettings settings)
        : base(serviceConfiguration)
    {
        _approvalRequester = approvalRequester.ThrowIfArgumentNull();
        _settings = settings.ThrowIfArgumentNull();
        _notificationService = notificationService.ThrowIfArgumentNull();
        _timesheetService = timesheetService.ThrowIfArgumentNull();
        _payCalculationService = payCalculationService.ThrowIfArgumentNull();
    }

    public async Task<List<ApprovalEventModel>> ListEvents(Guid timesheetId)
    {
        var visible = await (await VisibleTimesheets()).AnyAsync(x => x.Id == timesheetId);
        if (!visible)
            throw new EntityNotFoundException(nameof(_context.Timesheet));

        var items = await _context.ApprovalEvent
            .AsNoTracking()
            .Where(x => x.TimesheetId == timesheetId)
            .OrderBy(x => x.OccurredTimestamp)
            .ToListAsync();

        return items.Select(x => new ApprovalEventModel
        {
            ApprovalEventId = x.Id,
            EventType = x.EventType,
            OccurredUtc = x.OccurredTimestamp.ToLocalDateTime(),
            ActorName = x.ActorName,
            ViaApprovalLink = x.ViaApprovalLink,
            Reason = x.Reason,
            ShiftEntryId = x.ShiftEntryId,
            ExpenseId = x.ExpenseId,
        }).ToList();
    }

    public Task<TimesheetModel> Approve(Guid timesheetId, ApproveTimesheetModel model)
    {
        model.Validate();
        return Decide(timesheetId, true, null, model);
    }

    public Task<TimesheetModel> Reject(Guid timesheetId, RejectModel model)
    {
        model.Validate();
        return Decide(timesheetId, false, model.Reason, null);
    }

    /// <summary>
    /// Staff nudge: sends the facility's approvers a fresh link for a Submitted timesheet. Needs
    /// <c>TimesheetView</c> (agency staff). At most one per day per timesheet, the same limit as the daily job.
    /// </summary>
    public async Task<TimesheetModel> Remind(Guid timesheetId)
    {
        await RequirePermission(PermissionConstants.TimesheetView);

        var timesheet = await (await VisibleTimesheets()).FirstOrDefaultAsync(x => x.Id == timesheetId)
            .ThrowIfNotFoundAsync(nameof(_context.Timesheet));

        if (timesheet.Status != TimesheetStatusConstants.Submitted)
            throw new RequestValidationException(nameof(timesheetId), "Only a timesheet that is waiting for approval can be reminded.");

        var recentLinkCutoff = _dateService.CurrentDate.AddDays(_settings.ExpirationDays - 1);
        var sentToday = await _context.ApprovalLink.AsNoTracking()
            .AnyAsync(x => x.TimesheetId == timesheetId && x.ExpiresTimestamp > recentLinkCutoff);
        if (sentToday)
            throw new RequestValidationException(nameof(timesheetId), "The approver was already asked in the last 24 hours.");

        await _approvalRequester.RequestApproval(timesheetId, true);

        return await _timesheetService.Get(timesheetId);
    }

    /// <summary>
    /// Approves each listed timesheet in turn, exactly as if the approver had opened and approved it: its own price check, signature, approval event
    /// and message to the clinician. A timesheet that cannot be approved (not submitted, not theirs, no rate in force, name missing) is reported and the rest go on.
    /// </summary>
    public async Task<ApproveManyResultModel> ApproveMany(ApproveManyModel model)
    {
        model.Validate();
        var result = new ApproveManyResultModel();
        var signature = new ApproveTimesheetModel { FullName = model.FullName };

        foreach (var id in model.TimesheetIds.Distinct())
        {
            try
            {
                await DecideOne(id, true, null, signature);
                result.Approved.Add(id);
            }
            catch (Exception ex) when (ex is RequestValidationException or EntityNotFoundException)
            {
                // A failed attempt may have left unsaved changes behind; they must not ride along with the next timesheet's save.
                _context.ChangeTracker.Clear();
                var message = ex is RequestValidationException validation
                    ? validation.Errors?.Values.SelectMany(x => x).Select(x => x.Message).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? ex.Message
                    : "That timesheet is not waiting for your approval.";
                result.Failed.Add(new ApproveFailureModel { TimesheetId = id, Message = message });
            }
        }

        return result;
    }

    private async Task<TimesheetModel> Decide(Guid timesheetId, bool approve, string? reason, ApproveTimesheetModel? signature)
    {
        await DecideOne(timesheetId, approve, reason, signature);
        return await _timesheetService.Get(timesheetId);
    }

    private async Task DecideOne(Guid timesheetId, bool approve, string? reason, ApproveTimesheetModel? signature)
    {
        var caller = await RequirePermission(PermissionConstants.TimesheetApprove);

        var visible = await (await VisibleTimesheets()).AnyAsync(x => x.Id == timesheetId);
        if (!visible)
            throw new EntityNotFoundException(nameof(_context.Timesheet));

        var timesheet = await _context.Timesheet
            .Include(x => x.Assignment).ThenInclude(x => x.Clinician)
            .Include(x => x.Assignment).ThenInclude(x => x.Facility)
            .FirstAsync(x => x.Id == timesheetId);

        // Price it first: a timesheet that cannot be priced (no rate in force) is not approved, and the error says why.
        if (approve && timesheet.Status == TimesheetStatusConstants.Submitted)
            await _payCalculationService.CalculateTimesheet(timesheetId);

        var now = _dateService.CurrentDate;
        if (approve && timesheet.Status == TimesheetStatusConstants.Submitted)
            await ApprovalRules.SignApproval(_context, _userContextService, timesheet, signature, caller.Id, caller.DisplayName, false, now);
        ApprovalRules.DecideTimesheet(_context, timesheet, approve, reason, caller.Id, caller.DisplayName, false, now);
        await ApprovalRules.CloseLinks(_context, timesheet.Id, now);
        await _context.SaveChangesAsync();

        await NotifyClinician(timesheet, approve, reason);
    }

    private async Task NotifyClinician(DbEntity.Timesheet timesheet, bool approved, string? reason)
    {
        var request = await ApprovalNotices.ForClinician(_context, _settings, timesheet, approved, reason);
        if (request is not null)
            await _notificationService.Send(request);
    }
}
