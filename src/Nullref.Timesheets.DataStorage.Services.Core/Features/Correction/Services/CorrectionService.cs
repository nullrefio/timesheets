using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Correction.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Templates;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayCalculation.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Correction.Services;

public interface ICorrectionService
{
    [CommandMethod]
    Task<ShiftEntryModel> Request(Guid timesheetId, RequestCorrectionModel model);
    [CommandMethod]
    Task<ShiftEntryModel> RequestVoid(Guid timesheetId, RequestVoidModel model);
    [CommandMethod]
    Task Withdraw(Guid timesheetId, Guid shiftEntryId);
    [CommandMethod]
    Task Approve(Guid timesheetId, Guid shiftEntryId);
    [CommandMethod]
    Task Reject(Guid timesheetId, Guid shiftEntryId, RejectModel model);
}

/// <summary>
/// Changes to time that has already been approved (PLAN.md D7, <c>docs/pay-rules.md</c> section 6).
/// </summary>
/// <remarks>
/// <para>
/// Approved time is never edited. A correction is a new <c>shift_entry</c> with <c>adjusts_entry_id</c> pointing
/// at the entry it replaces (or no target when it adds missed time, or <c>is_void</c> when it only removes one),
/// a reason, and <c>correction_status = Pending</c>. A pending or rejected correction changes nothing: the
/// effective set (<see cref="Extensions.Effective(IQueryable{DbEntity.ShiftEntry}, IQueryable{DbEntity.ShiftEntry})"/>)
/// ignores it. Once an approver approves it, the replaced entry drops out of the effective set and the
/// correction takes its place; the timesheet's own status does not move.
/// </para>
/// <para>
/// Corrections are allowed on <c>Approved</c> and <c>Invoiced</c> timesheets. On an invoiced one the invoice stays
/// locked; the difference appears as a credit or debit line on the next invoice (step 10).
/// </para>
/// </remarks>
[ScopedLifetime]
public class CorrectionService : ServiceBase, ICorrectionService
{
    private readonly IApprovalRequester _approvalRequester;
    private readonly INotificationService _notificationService;
    private readonly IPayCalculationService _payCalculationService;
    private readonly ApprovalLinkSettings _settings;

    public CorrectionService(
        IServiceConfiguration serviceConfiguration, IApprovalRequester approvalRequester,
        INotificationService notificationService, IPayCalculationService payCalculationService, ApprovalLinkSettings settings)
        : base(serviceConfiguration)
    {
        _settings = settings.ThrowIfArgumentNull();
        _approvalRequester = approvalRequester.ThrowIfArgumentNull();
        _notificationService = notificationService.ThrowIfArgumentNull();
        _payCalculationService = payCalculationService.ThrowIfArgumentNull();
    }

    public async Task<ShiftEntryModel> Request(Guid timesheetId, RequestCorrectionModel model)
    {
        model.Validate();
        var caller = await RequirePermission(PermissionConstants.TimesheetRecord);

        var timesheet = await OwnCorrectableTimesheet(timesheetId);
        var target = model.AdjustsEntryId is null ? null : await EffectiveTarget(timesheet, model.AdjustsEntryId.Value);

        var (zone, start, end) = ShiftEntryRules.Resolve(timesheet, model.Start, model.End, model.UnpaidBreakMinutes);
        await ShiftEntryRules.ThrowIfOverlap(_context, timesheet.Assignment.ClinicianId, null, target?.Id, start, end);

        var entry = new DbEntity.ShiftEntry
        {
            TimesheetId = timesheet.Id,
            StartTimestamp = start.ToDateTimeUtc(),
            EndTimestamp = end.ToDateTimeUtc(),
            UnpaidBreakMinutes = model.UnpaidBreakMinutes,
            ShiftType = model.ShiftType,
            Unit = model.Unit,
            Note = model.Note,
            AdjustsEntryId = target?.Id,
            CorrectionStatus = CorrectionStatusConstants.Pending,
            AdjustmentReason = model.Reason,
        };

        await Save(timesheet, entry, caller, model.Reason);
        return entry.ToModel(zone);
    }

    public async Task<ShiftEntryModel> RequestVoid(Guid timesheetId, RequestVoidModel model)
    {
        model.Validate();
        var caller = await RequirePermission(PermissionConstants.TimesheetRecord);

        var timesheet = await OwnCorrectableTimesheet(timesheetId);
        var target = await EffectiveTarget(timesheet, model.AdjustsEntryId);

        // A void carries the target's times so the approver sees exactly what would go.
        var entry = new DbEntity.ShiftEntry
        {
            TimesheetId = timesheet.Id,
            StartTimestamp = target.StartTimestamp,
            EndTimestamp = target.EndTimestamp,
            UnpaidBreakMinutes = target.UnpaidBreakMinutes,
            ShiftType = target.ShiftType,
            Unit = target.Unit,
            Note = target.Note,
            AdjustsEntryId = target.Id,
            IsVoid = true,
            CorrectionStatus = CorrectionStatusConstants.Pending,
            AdjustmentReason = model.Reason,
        };

        await Save(timesheet, entry, caller, model.Reason);
        return entry.ToModel(DateTimeZoneProviders.Tzdb[timesheet.Assignment.Facility.TimeZoneId]);
    }

    public async Task Withdraw(Guid timesheetId, Guid shiftEntryId)
    {
        var caller = await RequirePermission(PermissionConstants.TimesheetRecord);

        var clinicianId = await GetCallerClinicianId();
        var timesheet = await _context.Timesheet
            .Include(x => x.Assignment)
            .FirstOrDefaultAsync(x => x.Id == timesheetId && x.Assignment.ClinicianId == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.Timesheet));

        var entry = await _context.ShiftEntry
            .FirstOrDefaultAsync(x => x.Id == shiftEntryId && x.TimesheetId == timesheetId && x.CorrectionStatus == CorrectionStatusConstants.Pending)
            .ThrowIfNotFoundAsync(nameof(_context.ShiftEntry));

        // Kept, marked rejected: the history shows it was asked for and taken back.
        ApprovalRules.DecideCorrection(_context, timesheet, entry, false, "Withdrawn by the clinician.", caller.Id, caller.DisplayName, false, _dateService.CurrentDate);
        await _context.SaveChangesAsync();
    }

    public Task Approve(Guid timesheetId, Guid shiftEntryId) => Decide(timesheetId, shiftEntryId, true, null);

    public Task Reject(Guid timesheetId, Guid shiftEntryId, RejectModel model)
    {
        model.Validate();
        return Decide(timesheetId, shiftEntryId, false, model.Reason);
    }

    private async Task Decide(Guid timesheetId, Guid shiftEntryId, bool approve, string? reason)
    {
        var caller = await RequirePermission(PermissionConstants.TimesheetApprove);

        if (!await (await VisibleTimesheets()).AnyAsync(x => x.Id == timesheetId))
            throw new EntityNotFoundException(nameof(_context.Timesheet));

        var timesheet = await _context.Timesheet
            .Include(x => x.Assignment).ThenInclude(x => x.Clinician)
            .Include(x => x.Assignment).ThenInclude(x => x.Facility)
            .FirstAsync(x => x.Id == timesheetId);

        var entry = await _context.ShiftEntry
            .FirstOrDefaultAsync(x => x.Id == shiftEntryId && x.TimesheetId == timesheetId)
            .ThrowIfNotFoundAsync(nameof(_context.ShiftEntry));

        if (approve && !entry.IsVoid)
        {
            // Other time may have been recorded since the request; the same no-overlap rule holds at approval.
            await ShiftEntryRules.ThrowIfOverlap(
                _context, timesheet.Assignment.ClinicianId, entry.Id, entry.AdjustsEntryId,
                FacilityCalendar.FromUtc(entry.StartTimestamp), FacilityCalendar.FromUtc(entry.EndTimestamp));
        }

        var now = _dateService.CurrentDate;
        ApprovalRules.DecideCorrection(_context, timesheet, entry, approve, reason, caller.Id, caller.DisplayName, false, now);

        var othersPending = await _context.ShiftEntry
            .AnyAsync(x => x.TimesheetId == timesheetId && x.Id != entry.Id && x.CorrectionStatus == CorrectionStatusConstants.Pending);
        if (!othersPending)
            await ApprovalRules.CloseLinks(_context, timesheetId, now);

        await _context.SaveChangesAsync();

        // The approved correction changes the effective entries, so the stored lines are recalculated.
        if (approve)
            await _payCalculationService.CalculateTimesheet(timesheetId);

        var clinician = timesheet.Assignment.Clinician;
        if (!string.IsNullOrEmpty(clinician.Email))
        {
            await _notificationService.Send(new NotificationRequest
            {
                Kind = NotificationKindConstants.CorrectionDecided,
                RecipientUserId = clinician.AppUserId,
                Email = clinician.Email,
                Name = $"{clinician.FirstName} {clinician.LastName}",
                RelatedEntityType = "Timesheet",
                RelatedEntityId = timesheet.Id,
                Data = new NotificationData()
                    .With("week", NotificationFormat.Week(timesheet.WeekStart))
                    .With("outcome", approve ? "approved" : "rejected")
                    .With("detail", approve ? "The corrected time now counts." : $"Reason: {reason}")
                    .With("url", $"{_settings.WebsiteBaseUrl.TrimEnd('/')}/timesheets/{timesheet.Id}"),
            });
        }
    }

    /// <summary>The caller's own timesheet, tracked, if it is in a state that takes corrections.</summary>
    private async Task<DbEntity.Timesheet> OwnCorrectableTimesheet(Guid timesheetId)
    {
        var clinicianId = await GetCallerClinicianId();

        var timesheet = await _context.Timesheet
            .Include(x => x.Assignment).ThenInclude(x => x.Facility)
            .FirstOrDefaultAsync(x => x.Id == timesheetId && x.Assignment.ClinicianId == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.Timesheet));

        if (timesheet.Status is not (TimesheetStatusConstants.Approved or TimesheetStatusConstants.Invoiced))
            throw new RequestValidationException(nameof(timesheetId), "Corrections are for approved time. Edit a draft or rejected timesheet directly; wait for a submitted one to be decided.");

        return timesheet;
    }

    /// <summary>An entry of the timesheet that currently counts and has no correction already waiting.</summary>
    private async Task<DbEntity.ShiftEntry> EffectiveTarget(DbEntity.Timesheet timesheet, Guid entryId)
    {
        var target = await _context.ShiftEntry
            .Where(x => x.TimesheetId == timesheet.Id && x.Id == entryId)
            .Effective(_context.ShiftEntry)
            .FirstOrDefaultAsync()
            .ThrowIfNotFoundAsync(nameof(_context.ShiftEntry));

        var pending = await _context.ShiftEntry
            .AnyAsync(x => x.AdjustsEntryId == entryId && x.CorrectionStatus == CorrectionStatusConstants.Pending);
        if (pending)
            throw new RequestValidationException("AdjustsEntryId", "A correction for that entry is already waiting for a decision.");

        return target;
    }

    private async Task Save(DbEntity.Timesheet timesheet, DbEntity.ShiftEntry entry, DbEntity.AppUser caller, string reason)
    {
        _context.ShiftEntry.Add(entry);
        _context.ApprovalEvent.Add(new DbEntity.ApprovalEvent
        {
            TimesheetId = timesheet.Id,
            EventType = ApprovalEventTypeConstants.CorrectionSubmitted,
            OccurredTimestamp = _dateService.CurrentDate,
            ActorUserId = caller.Id,
            ActorName = caller.DisplayName,
            Reason = reason,
            ShiftEntryId = entry.Id,
        });
        await _context.SaveChangesAsync();

        await _approvalRequester.RequestApproval(timesheet.Id, false);
    }
}
