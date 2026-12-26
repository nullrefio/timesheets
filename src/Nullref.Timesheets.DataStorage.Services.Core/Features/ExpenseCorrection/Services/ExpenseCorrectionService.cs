using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ExpenseCorrection.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Templates;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.ExpenseCorrection.Services;

public interface IExpenseCorrectionService
{
    [CommandMethod]
    Task<ExpenseModel> Request(Guid timesheetId, Guid expenseId, RequestExpenseCorrectionModel model);
    [CommandMethod]
    Task<ExpenseModel> RequestVoid(Guid timesheetId, Guid expenseId, RequestExpenseVoidModel model);
    [CommandMethod]
    Task Withdraw(Guid timesheetId, Guid correctionId);
    [CommandMethod]
    Task Approve(Guid timesheetId, Guid correctionId);
    [CommandMethod]
    Task Reject(Guid timesheetId, Guid correctionId, RejectModel model);
}

/// <summary>
/// Changes to expenses that have already been approved (PLAN.md D7, Step 32), mirroring shift corrections.
/// </summary>
/// <remarks>
/// <para>
/// An approved expense is never edited. A correction is a new <c>expense</c> row with <c>adjusts_expense_id</c> pointing at the one it
/// replaces (or <c>is_void</c> when it only removes it), a reason, and <c>correction_status = Pending</c>. A pending or rejected
/// correction changes nothing: <see cref="DerivedTotals.EffectiveExpenses"/> ignores it. Once an approver accepts it, the replaced expense
/// drops out and the correction takes its place. The correction is priced and checked against the facility's caps like any expense.
/// </para>
/// <para>
/// Corrections are allowed on Approved and Invoiced timesheets. What the correction changes is settled on the next invoice (a credit or
/// debit line, if the expense was invoiced) and the next payroll batch (an adjustment line, if it was paid): the builders compare what
/// each expense is now worth with the ledger lines already issued for it, using the same <c>LedgerDelta</c> rule as time.
/// </para>
/// </remarks>
[ScopedLifetime]
public class ExpenseCorrectionService : ServiceBase, IExpenseCorrectionService
{
    private readonly IApprovalRequester _approvalRequester;
    private readonly INotificationService _notificationService;
    private readonly ApprovalLinkSettings _settings;

    public ExpenseCorrectionService(
        IServiceConfiguration serviceConfiguration, IApprovalRequester approvalRequester,
        INotificationService notificationService, ApprovalLinkSettings settings)
        : base(serviceConfiguration)
    {
        _settings = settings.ThrowIfArgumentNull();
        _approvalRequester = approvalRequester.ThrowIfArgumentNull();
        _notificationService = notificationService.ThrowIfArgumentNull();
    }

    public async Task<ExpenseModel> Request(Guid timesheetId, Guid expenseId, RequestExpenseCorrectionModel model)
    {
        model.Validate();
        var caller = await RequirePermission(PermissionConstants.TimesheetRecord);

        var timesheet = await OwnCorrectableTimesheet(timesheetId);
        var target = await EffectiveTarget(timesheet, expenseId);
        ExpenseService.ValidateDate(timesheet, model);

        var entity = new DbEntity.Expense
        {
            TimesheetId = timesheet.Id,
            AdjustsExpenseId = target.Id,
            CorrectionStatus = CorrectionStatusConstants.Pending,
            AdjustmentReason = model.Reason,
        };

        await ExpenseService.ApplyPriced(_context, entity, model, timesheet, [target.Id]);
        await Save(timesheet, entity, caller, model.Reason);
        return entity.ToModel();
    }

    public async Task<ExpenseModel> RequestVoid(Guid timesheetId, Guid expenseId, RequestExpenseVoidModel model)
    {
        model.Validate();
        var caller = await RequirePermission(PermissionConstants.TimesheetRecord);

        var timesheet = await OwnCorrectableTimesheet(timesheetId);
        var target = await EffectiveTarget(timesheet, expenseId);

        // A void carries the target's values so the approver sees exactly what would go.
        var entity = new DbEntity.Expense
        {
            TimesheetId = timesheet.Id,
            ExpenseType = target.ExpenseType,
            ExpenseDate = target.ExpenseDate,
            Description = target.Description,
            PayAmount = target.PayAmount,
            BillAmount = target.BillAmount,
            Miles = target.Miles,
            PayRatePerMile = target.PayRatePerMile,
            BillRatePerMile = target.BillRatePerMile,
            FromText = target.FromText,
            ToText = target.ToText,
            IsBillable = target.IsBillable,
            AdjustsExpenseId = target.Id,
            IsVoid = true,
            CorrectionStatus = CorrectionStatusConstants.Pending,
            AdjustmentReason = model.Reason,
        };

        await Save(timesheet, entity, caller, model.Reason);
        return entity.ToModel();
    }

    public async Task Withdraw(Guid timesheetId, Guid correctionId)
    {
        var caller = await RequirePermission(PermissionConstants.TimesheetRecord);

        var clinicianId = await GetCallerClinicianId();
        var timesheet = await _context.Timesheet
            .Include(x => x.Assignment)
            .FirstOrDefaultAsync(x => x.Id == timesheetId && x.Assignment.ClinicianId == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.Timesheet));

        var entity = await _context.Expense
            .FirstOrDefaultAsync(x => x.Id == correctionId && x.TimesheetId == timesheetId && x.CorrectionStatus == CorrectionStatusConstants.Pending)
            .ThrowIfNotFoundAsync(nameof(_context.Expense));

        // Kept, marked rejected: the history shows it was asked for and taken back.
        ApprovalRules.DecideExpenseCorrection(_context, timesheet, entity, false, "Withdrawn by the clinician.", caller.Id, caller.DisplayName, false, _dateService.CurrentDate);
        await _context.SaveChangesAsync();
    }

    public Task Approve(Guid timesheetId, Guid correctionId) => Decide(timesheetId, correctionId, true, null);

    public Task Reject(Guid timesheetId, Guid correctionId, RejectModel model)
    {
        model.Validate();
        return Decide(timesheetId, correctionId, false, model.Reason);
    }

    private async Task Decide(Guid timesheetId, Guid correctionId, bool approve, string? reason)
    {
        var caller = await RequirePermission(PermissionConstants.TimesheetApprove);

        if (!await (await VisibleTimesheets()).AnyAsync(x => x.Id == timesheetId))
            throw new EntityNotFoundException(nameof(_context.Timesheet));

        var timesheet = await _context.Timesheet
            .Include(x => x.Assignment).ThenInclude(x => x.Clinician)
            .FirstAsync(x => x.Id == timesheetId);

        var entity = await _context.Expense
            .FirstOrDefaultAsync(x => x.Id == correctionId && x.TimesheetId == timesheetId)
            .ThrowIfNotFoundAsync(nameof(_context.Expense));

        var now = _dateService.CurrentDate;
        ApprovalRules.DecideExpenseCorrection(_context, timesheet, entity, approve, reason, caller.Id, caller.DisplayName, false, now);

        var othersPending =
            await _context.ShiftEntry.AnyAsync(x => x.TimesheetId == timesheetId && x.CorrectionStatus == CorrectionStatusConstants.Pending)
            || await _context.Expense.AnyAsync(x => x.TimesheetId == timesheetId && x.Id != entity.Id && x.CorrectionStatus == CorrectionStatusConstants.Pending);
        if (!othersPending)
            await ApprovalRules.CloseLinks(_context, timesheetId, now);

        await _context.SaveChangesAsync();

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
                    .With("detail", approve ? "The corrected expense now counts." : $"Reason: {reason}")
                    .With("url", $"{_settings.WebsiteBaseUrl.TrimEnd('/')}/timesheets/{timesheet.Id}"),
            });
        }
    }

    /// <summary>The caller's own timesheet, tracked, with the facility, if it is in a state that takes corrections.</summary>
    private async Task<DbEntity.Timesheet> OwnCorrectableTimesheet(Guid timesheetId)
    {
        var clinicianId = await GetCallerClinicianId();

        var timesheet = await _context.Timesheet
            .Include(x => x.Assignment).ThenInclude(x => x.Facility)
            .FirstOrDefaultAsync(x => x.Id == timesheetId && x.Assignment.ClinicianId == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.Timesheet));

        if (timesheet.Status is not (TimesheetStatusConstants.Approved or TimesheetStatusConstants.Invoiced))
            throw new RequestValidationException(nameof(timesheetId), "Corrections are for approved expenses. Edit a draft or rejected timesheet directly; wait for a submitted one to be decided.");

        return timesheet;
    }

    /// <summary>An expense of the timesheet that currently counts and has no correction already waiting.</summary>
    private async Task<DbEntity.Expense> EffectiveTarget(DbEntity.Timesheet timesheet, Guid expenseId)
    {
        var all = await _context.Expense.Where(x => x.TimesheetId == timesheet.Id).ToListAsync();

        var target = DerivedTotals.EffectiveExpenses(all).FirstOrDefault(x => x.Id == expenseId)
            ?? throw new EntityNotFoundException(nameof(_context.Expense));

        if (all.Any(x => x.AdjustsExpenseId == expenseId && x.CorrectionStatus == CorrectionStatusConstants.Pending))
            throw new RequestValidationException("ExpenseId", "A correction for that expense is already waiting for a decision.");

        return target;
    }

    private async Task Save(DbEntity.Timesheet timesheet, DbEntity.Expense entity, DbEntity.AppUser caller, string reason)
    {
        _context.Expense.Add(entity);
        _context.ApprovalEvent.Add(new DbEntity.ApprovalEvent
        {
            TimesheetId = timesheet.Id,
            EventType = ApprovalEventTypeConstants.CorrectionSubmitted,
            OccurredTimestamp = _dateService.CurrentDate,
            ActorUserId = caller.Id,
            ActorName = caller.DisplayName,
            Reason = reason,
            ExpenseId = entity.Id,
        });
        await _context.SaveChangesAsync();

        await _approvalRequester.RequestApproval(timesheet.Id, false);
    }
}
