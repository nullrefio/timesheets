using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Utilities;

/// <summary>
/// The state changes of an approval decision, shared by the signed-in path and the emailed-link path so
/// the two cannot drift apart. Nothing here saves; the caller does, once.
/// </summary>
public static class ApprovalRules
{
    public static void DecideTimesheet(
        DataContext context, DbEntity.Timesheet timesheet, bool approve, string? reason,
        Guid? actorUserId, string actorName, bool viaLink, DateTime now)
    {
        if (timesheet.Status != TimesheetStatusConstants.Submitted)
            throw new RequestValidationException("TimesheetId", "Only a submitted timesheet can be approved or rejected.");

        timesheet.Status = approve ? TimesheetStatusConstants.Approved : TimesheetStatusConstants.Rejected;
        timesheet.ApprovedTimestamp = approve ? now : null;

        context.ApprovalEvent.Add(new DbEntity.ApprovalEvent
        {
            TimesheetId = timesheet.Id,
            EventType = approve ? ApprovalEventTypeConstants.Approved : ApprovalEventTypeConstants.Rejected,
            OccurredTimestamp = now,
            ActorUserId = actorUserId,
            ActorName = actorName,
            ViaApprovalLink = viaLink,
            Reason = approve ? null : reason,
        });
    }

    public static void DecideCorrection(
        DataContext context, DbEntity.Timesheet timesheet, DbEntity.ShiftEntry entry, bool approve, string? reason,
        Guid? actorUserId, string actorName, bool viaLink, DateTime now)
    {
        if (entry.TimesheetId != timesheet.Id || entry.CorrectionStatus != CorrectionStatusConstants.Pending)
            throw new RequestValidationException("ShiftEntryId", "That correction is not waiting for a decision.");

        entry.CorrectionStatus = approve ? CorrectionStatusConstants.Approved : CorrectionStatusConstants.Rejected;

        context.ApprovalEvent.Add(new DbEntity.ApprovalEvent
        {
            TimesheetId = timesheet.Id,
            EventType = approve ? ApprovalEventTypeConstants.CorrectionApproved : ApprovalEventTypeConstants.CorrectionRejected,
            OccurredTimestamp = now,
            ActorUserId = actorUserId,
            ActorName = actorName,
            ViaApprovalLink = viaLink,
            Reason = approve ? null : reason,
            ShiftEntryId = entry.Id,
        });
    }

    public static void DecideExpenseCorrection(
        DataContext context, DbEntity.Timesheet timesheet, DbEntity.Expense expense, bool approve, string? reason,
        Guid? actorUserId, string actorName, bool viaLink, DateTime now)
    {
        if (expense.TimesheetId != timesheet.Id || expense.CorrectionStatus != CorrectionStatusConstants.Pending)
            throw new RequestValidationException("ExpenseId", "That correction is not waiting for a decision.");

        expense.CorrectionStatus = approve ? CorrectionStatusConstants.Approved : CorrectionStatusConstants.Rejected;

        context.ApprovalEvent.Add(new DbEntity.ApprovalEvent
        {
            TimesheetId = timesheet.Id,
            EventType = approve ? ApprovalEventTypeConstants.CorrectionApproved : ApprovalEventTypeConstants.CorrectionRejected,
            OccurredTimestamp = now,
            ActorUserId = actorUserId,
            ActorName = actorName,
            ViaApprovalLink = viaLink,
            Reason = approve ? null : reason,
            ExpenseId = expense.Id,
        });
    }

    /// <summary>Spends every outstanding link of a timesheet once a decision has been made.</summary>
    /// <summary>
    /// Records the approver's signature on an approval. When the facility asks approvers to sign, the typed name must be the approver's
    /// own; otherwise the approval is recorded under the account name, with whatever name was typed kept as typed. Needs
    /// <c>Assignment.Facility</c> loaded. Does not save.
    /// </summary>
    public static async Task SignApproval(
        DataContext context, IUserContextService userContext, DbEntity.Timesheet timesheet, ApproveTimesheetModel? signature,
        Guid approverUserId, string approverName, bool viaLink, DateTime now)
    {
        var typed = signature?.FullName;
        if (timesheet.Assignment.Facility.ApproverAttestation)
            AttestationRules.RequireName(typed, approverName);
        else if (!string.IsNullOrWhiteSpace(typed) && !AttestationRules.NamesMatch(typed, [approverName]))
            throw new RequestValidationException("FullName", "The name does not match the name on your profile. Type your full name as it appears there, or leave it empty.");

        var wasTyped = !string.IsNullOrWhiteSpace(typed);
        var submissionNumber = await context.ApprovalEvent.CountAsync(x => x.TimesheetId == timesheet.Id && x.EventType == ApprovalEventTypeConstants.Submitted);
        AttestationRules.Record(context, userContext, timesheet.Id, AttestationRoleConstants.Approver, approverUserId,
            wasTyped ? typed!.Trim() : approverName, wasTyped, Math.Max(1, submissionNumber), viaLink, now);
    }

    public static async Task CloseLinks(DataContext context, Guid timesheetId, DateTime now)
    {
        var links = await context.ApprovalLink
            .Where(x => x.TimesheetId == timesheetId && x.UsedTimestamp == null)
            .ToListAsync();

        foreach (var link in links)
            link.UsedTimestamp = now;
    }

    public static bool HasPendingCorrections(DbEntity.Timesheet timesheet)
        => timesheet.ShiftEntryList.Any(x => x.CorrectionStatus == CorrectionStatusConstants.Pending)
            || timesheet.ExpenseList.Any(x => x.CorrectionStatus == CorrectionStatusConstants.Pending);
}
