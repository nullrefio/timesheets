using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Flag.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Services;

public interface ITimesheetService
{
    [QueryMethod]
    Task<PaginatedResponseModel<TimesheetListModel>> List(TimesheetQueryModel query);
    [QueryMethod]
    Task<TimesheetBoardModel> Board(TimesheetBoardQueryModel query);
    [QueryMethod("Find")]
    Task<TimesheetModel> Get(Guid timesheetId);
    [CommandMethod]
    Task<TimesheetModel> Open(OpenTimesheetModel model);
    [CommandMethod]
    Task<TimesheetModel> Submit(Guid timesheetId, SubmitTimesheetModel model);
}

/// <summary>
/// A clinician's week at one assignment: one timesheet per (assignment, week), created on first use.
/// </summary>
/// <remarks>
/// <para>
/// The week is the seven local dates starting on the facility's week-start day, in the facility's zone;
/// a shift is filed under the week of its start (<c>docs/pay-rules.md</c> section 1).
/// </para>
/// <para>
/// Lifecycle: <c>Draft</c> → <c>Submitted</c> → <c>Approved</c> | <c>Rejected</c> → (clinician fixes, submits
/// again) → ... → <c>Invoiced</c>. A rejected timesheet is editable again; that is the point of a rejection
/// reason. Submitting writes an <c>approval_event</c> so the history is complete.
/// </para>
/// </remarks>
[ScopedLifetime]
public class TimesheetService : ServiceBase, ITimesheetService
{
    private readonly IApprovalRequester _approvalRequester;
    private readonly ITimesheetFlagger _flagger;

    public TimesheetService(IServiceConfiguration serviceConfiguration, IApprovalRequester approvalRequester, ITimesheetFlagger flagger)
        : base(serviceConfiguration)
    {
        _approvalRequester = approvalRequester.ThrowIfArgumentNull();
        _flagger = flagger.ThrowIfArgumentNull();
    }

    public async Task<PaginatedResponseModel<TimesheetListModel>> List(TimesheetQueryModel query)
    {
        query.Validate();

        var canSeeBill = RolePermissions.Has((await GetCaller()).Role, PermissionConstants.BillRateView);
        return await (await Filtered(query))
            .WithBoardIncludes()
            .Mapper(query, x => x.ToBoardModel(canSeeBill))
            .ApplySort()
            .ToPagedModel();
    }

    public async Task<TimesheetBoardModel> Board(TimesheetBoardQueryModel query)
    {
        query.Validate();

        var canSeeBill = RolePermissions.Has((await GetCaller()).Role, PermissionConstants.BillRateView);
        var filtered = await Filtered(query);

        var totals = await filtered
            .GroupBy(x => x.Status)
            .Select(g => new { Status = g.Key, Count = g.Count(), Minutes = g.Sum(x => x.PaidMinutes), Bill = g.Sum(x => x.BillTotal) })
            .ToListAsync();

        var columns = new List<TimesheetBoardColumnModel>();
        foreach (var status in Enum.GetValues<TimesheetStatusConstants>().Where(x => x != TimesheetStatusConstants.Unknown))
        {
            var total = totals.FirstOrDefault(x => x.Status == status);
            var first = total is null
                ? new List<TimesheetListModel>()
                : (await filtered.Where(x => x.Status == status)
                    .WithBoardIncludes()
                    .Mapper(query, x => x.ToBoardModel(canSeeBill))
                    .ApplySort()
                    .ToPagedModel()).Items;

            columns.Add(new TimesheetBoardColumnModel
            {
                Status = status,
                Count = total?.Count ?? 0,
                TotalPaidMinutes = total?.Minutes ?? 0,
                BillTotal = canSeeBill ? total?.Bill ?? 0m : null,
                Items = first,
            });
        }

        return new TimesheetBoardModel { PageSize = query.PageSize, Columns = columns };
    }

    /// <summary>What the caller may see, narrowed by the filters (and the search words, matched against clinician and facility).</summary>
    private async Task<IQueryable<DbEntity.Timesheet>> Filtered(ITimesheetFilter filter)
    {
        var from = filter.From?.ToDateOnly();
        var to = filter.To?.ToDateOnly();

        return (await VisibleTimesheets())
            .WhereNotNull(filter.AssignmentId, v => x => x.AssignmentId == v)
            .WhereNotNull(filter.FacilityId, v => x => x.Assignment.FacilityId == v)
            .WhereNotNull(filter.ClinicianId, v => x => x.Assignment.ClinicianId == v)
            .WhereNotNull(filter.AccountManagerUserId, v => x => x.Assignment.AccountManagerUserId == v)
            .WhereNotNull(filter.Status, v => x => x.Status == v)
            .WhereNotNull(filter.WorkerType, v => x => x.Assignment.Clinician.WorkerType == v)
            .WhereNotNull(filter.Flagged, v => x => x.FlagList.Any(f => f.AcknowledgedTimestamp == null) == v)
            .WhereNotNull(from, v => x => x.WeekStart >= v)
            .WhereNotNull(to, v => x => x.WeekStart <= v)
            .WhereContainsCi(_context.Database.IsRelational(), filter.Search,
                x => x.Assignment.Clinician.FirstName, x => x.Assignment.Clinician.LastName, x => x.Assignment.Facility.Name, x => x.Assignment.Title);
    }

    public async Task<TimesheetModel> Get(Guid timesheetId)
    {
        var entity = await (await VisibleTimesheets())
            .Include(x => x.Assignment).ThenInclude(x => x.Clinician)
            .Include(x => x.Assignment).ThenInclude(x => x.Facility)
            .Include(x => x.ShiftEntryList)
            .Include(x => x.ExpenseList)
            .Include(x => x.FlagList)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == timesheetId)
            .ThrowIfNotFoundAsync(nameof(_context.Timesheet));

        var model = entity.ToDetailModel();
        model.DefaultBreakMinutes = entity.Assignment.Facility.DefaultBreakMinutes;
        model.LastShift = await LastShiftOn(entity.AssignmentId, entity.Assignment.Facility.TimeZoneId);
        model.CredentialGate = entity.Assignment.Facility.CredentialGate;
        if (entity.Status is TimesheetStatusConstants.Draft or TimesheetStatusConstants.Rejected or TimesheetStatusConstants.Submitted)
        {
            model.CredentialIssues = (await CredentialChecks.Gaps(_context, entity)).Select(CredentialService.ToIssue).ToList();
            model.CredentialGateOverridden = model.CredentialIssues.Count > 0 && await CredentialOverridden(entity.Id);
        }

        return model;
    }

    /// <summary>The most recent shift that counts on the assignment, as a pattern with no date. Null when there is none yet.</summary>
    private async Task<ShiftDefaultsModel?> LastShiftOn(Guid assignmentId, string timeZoneId)
    {
        var last = await _context.ShiftEntry
            .AsNoTracking()
            .Where(x => x.Timesheet.AssignmentId == assignmentId)
            .Effective(_context.ShiftEntry)
            .OrderByDescending(x => x.StartTimestamp).ThenBy(x => x.Id)
            .FirstOrDefaultAsync();
        if (last is null)
            return null;

        var zone = DateTimeZoneProviders.Tzdb[timeZoneId];
        var start = FacilityCalendar.ToLocal(FacilityCalendar.FromUtc(last.StartTimestamp), zone);
        var end = FacilityCalendar.ToLocal(FacilityCalendar.FromUtc(last.EndTimestamp), zone);
        return new ShiftDefaultsModel
        {
            StartMinute = start.TimeOfDay.Hour * 60 + start.TimeOfDay.Minute,
            DurationMinutes = (int)Period.Between(start, end, PeriodUnits.Minutes).Minutes,
            UnpaidBreakMinutes = last.UnpaidBreakMinutes,
            ShiftType = last.ShiftType,
            Unit = last.Unit,
        };
    }

    public async Task<TimesheetModel> Open(OpenTimesheetModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.TimesheetRecord);

        var assignment = await OwnAssignment(model.AssignmentId);
        var facility = assignment.Facility;

        var weekStart = FacilityCalendar.WeekStartOf(model.Date, facility.WeekStartDay);
        var weekEnd = FacilityCalendar.WeekEndOf(weekStart);

        // The week must touch the assignment, or there is nothing to record.
        if (weekEnd.ToDateOnly() < assignment.StartDate || weekStart.ToDateOnly() > assignment.EndDate)
            throw new RequestValidationException(nameof(model.Date), "That week is outside the assignment dates.");

        var weekDate = weekStart.ToDateOnly();
        var existing = await _context.Timesheet
            .FirstOrDefaultAsync(x => x.AssignmentId == assignment.Id && x.WeekStart == weekDate);

        if (existing is null)
        {
            existing = new DbEntity.Timesheet { AssignmentId = assignment.Id, WeekStart = weekDate };
            _context.Timesheet.Add(existing);
            await _context.SaveChangesAsync();
        }

        return await Get(existing.Id);
    }

    public async Task<TimesheetModel> Submit(Guid timesheetId, SubmitTimesheetModel model)
    {
        model.Validate();
        var caller = await RequirePermission(PermissionConstants.TimesheetRecord);

        var entity = await OwnTimesheet(timesheetId);

        if (!entity.Status.IsEditable())
            throw new RequestValidationException(nameof(timesheetId), "Only a draft or rejected timesheet can be submitted.");

        var hasTime = entity.ShiftEntryList.Effective().Any();
        if (!hasTime)
            throw new RequestValidationException(nameof(timesheetId), "A timesheet with no shifts cannot be submitted.");

        // An expense over its receipt threshold needs a receipt; the message names the row so the page can point to it.
        var missing = await ExpenseRules.MissingReceipts(_context, entity.Id, entity.Assignment.FacilityId);
        if (missing.Count > 0)
        {
            var (expense, threshold) = missing[0];
            throw new RequestValidationException(
                $"Expenses.{expense.Id}",
                $"Add a receipt to the {ExpenseRules.TypeLabel(expense.ExpenseType).ToLowerInvariant()} expense \"{expense.Description}\" on {expense.ExpenseDate:yyyy-MM-dd} ({ExpenseRules.Money(expense.PayAmount)}); expenses over {ExpenseRules.Money(threshold)} need one.");
        }

        // A required credential that did not cover a worked day blocks the submit when the facility says so, unless staff cleared it.
        var gaps = await CredentialChecks.Gaps(_context, entity);
        if (gaps.Count > 0 && entity.Assignment.Facility.CredentialGate == CredentialGateConstants.Block && !await CredentialOverridden(entity.Id))
        {
            throw new RequestValidationException(
                "CredentialIssues",
                string.Join(" ", gaps.Select(x => x.Message)) + " Renew it under My credentials, or ask the agency to clear it.");
        }

        // The typed name has to be the clinician's own: the profile name, or the name on the clinician record.
        var clinicianName = await _context.Clinician.AsNoTracking()
            .Where(x => x.Id == entity.Assignment.ClinicianId)
            .Select(x => x.FirstName + " " + x.LastName)
            .FirstAsync();
        AttestationRules.RequireName(model.FullName, caller.DisplayName, clinicianName);

        var now = _dateService.CurrentDate;
        var submissionNumber = await _context.ApprovalEvent.CountAsync(x => x.TimesheetId == entity.Id && x.EventType == ApprovalEventTypeConstants.Submitted) + 1;
        AttestationRules.Record(_context, _userContextService, entity.Id, AttestationRoleConstants.Clinician, caller.Id, model.FullName, true, submissionNumber, false, now);
        entity.Status = TimesheetStatusConstants.Submitted;
        entity.SubmittedTimestamp = now;

        _context.ApprovalEvent.Add(new DbEntity.ApprovalEvent
        {
            TimesheetId = entity.Id,
            EventType = ApprovalEventTypeConstants.Submitted,
            OccurredTimestamp = now,
            ActorUserId = caller.Id,
            ActorName = caller.DisplayName,
        });

        await _context.SaveChangesAsync();

        // What looks unusual is worked out once the time is final, so the approver's first look already has the flags.
        await _flagger.Refresh(entity.Id);

        // After the save: if sending fails the timesheet is still submitted, staff can decide it in the app,
        // and the daily reminder job issues fresh links.
        await _approvalRequester.RequestApproval(entity.Id, false);

        return await Get(entity.Id);
    }

    private Task<bool> CredentialOverridden(Guid timesheetId)
        => _context.ApprovalEvent.AnyAsync(x => x.TimesheetId == timesheetId && x.EventType == ApprovalEventTypeConstants.CredentialOverride);

    /// <summary>The caller's own assignment (with facility), or 404.</summary>
    private async Task<DbEntity.Assignment> OwnAssignment(Guid assignmentId)
    {
        var clinicianId = await GetCallerClinicianId();

        var assignment = await _context.Assignment
            .AsNoTracking()
            .Include(x => x.Facility)
            .FirstOrDefaultAsync(x => x.Id == assignmentId && x.ClinicianId == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.Assignment));

        if (assignment.Status != AssignmentStatusConstants.Active)
            throw new RequestValidationException(nameof(assignmentId), "Time can be recorded only on an active assignment.");

        return assignment;
    }

    /// <summary>The caller's own timesheet, tracked, with entries and facility, or 404.</summary>
    private async Task<DbEntity.Timesheet> OwnTimesheet(Guid timesheetId)
    {
        var clinicianId = await GetCallerClinicianId();

        return await _context.Timesheet
            .Include(x => x.ShiftEntryList)
            .Include(x => x.ExpenseList)
            .Include(x => x.Assignment).ThenInclude(x => x.Facility)
            .FirstOrDefaultAsync(x => x.Id == timesheetId && x.Assignment.ClinicianId == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.Timesheet));
    }
}
