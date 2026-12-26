using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayCalculation.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;

public interface IApprovalLinkService
{
    [QueryMethod("Find")]
    Task<TimesheetModel> Get(string token);
    [CommandMethod]
    Task<TimesheetModel> Approve(string token, ApproveTimesheetModel model);
    [CommandMethod]
    Task<TimesheetModel> Reject(string token, RejectModel model);
}

/// <summary>
/// Approving or rejecting through the emailed private link (PLAN.md D3). Anonymous: the token is the
/// credential, so there is no caller and no permission check.
/// </summary>
/// <remarks>
/// <para>
/// The token is 256 bits of randomness; only its SHA-256 hash is stored. A token that is unknown, expired,
/// already used, or whose approver has since been deactivated gets the same 404 whichever it is, so the
/// endpoint cannot be used to learn which tokens exist. The API rate-limits it.
/// </para>
/// <para>
/// A link decides one thing: the timesheet if it is submitted, otherwise the timesheet's pending
/// corrections as a set (a correction request sends its own link). Using it spends it and every other
/// outstanding link of the timesheet. Viewing it does not.
/// </para>
/// </remarks>
[ScopedLifetime]
public class ApprovalLinkService : ServiceBase, IApprovalLinkService
{
    private readonly IPayCalculationService _payCalculationService;

    public ApprovalLinkService(IServiceConfiguration serviceConfiguration, IPayCalculationService payCalculationService)
        : base(serviceConfiguration)
    {
        _payCalculationService = payCalculationService.ThrowIfArgumentNull();
    }

    public async Task<TimesheetModel> Get(string token)
    {
        var (_, timesheet, _) = await Load(token);
        return timesheet.ToDetailModel();
    }

    public Task<TimesheetModel> Approve(string token, ApproveTimesheetModel model)
    {
        model.Validate();
        return Decide(token, true, null, model);
    }

    public Task<TimesheetModel> Reject(string token, RejectModel model)
    {
        model.Validate();
        return Decide(token, false, model.Reason, null);
    }

    private async Task<TimesheetModel> Decide(string token, bool approve, string? reason, ApproveTimesheetModel? signature)
    {
        var (link, timesheet, approver) = await Load(token);
        var now = _dateService.CurrentDate;

        var isTimesheetDecision = timesheet.Status == TimesheetStatusConstants.Submitted;

        if (isTimesheetDecision)
        {
            // Price it first: a timesheet that cannot be priced is not approved, and the link stays usable.
            if (approve)
                await _payCalculationService.CalculateTimesheet(timesheet.Id);

            if (approve)
                await ApprovalRules.SignApproval(_context, _userContextService, timesheet, signature, approver.Id, approver.DisplayName, true, now);

            ApprovalRules.DecideTimesheet(_context, timesheet, approve, reason, approver.Id, approver.DisplayName, true, now);
        }
        else
        {
            foreach (var entry in timesheet.ShiftEntryList.Where(x => x.CorrectionStatus == CorrectionStatusConstants.Pending).ToList())
                ApprovalRules.DecideCorrection(_context, timesheet, entry, approve, reason, approver.Id, approver.DisplayName, true, now);

            foreach (var expense in timesheet.ExpenseList.Where(x => x.CorrectionStatus == CorrectionStatusConstants.Pending).ToList())
                ApprovalRules.DecideExpenseCorrection(_context, timesheet, expense, approve, reason, approver.Id, approver.DisplayName, true, now);
        }

        link.UsedTimestamp = now;
        await ApprovalRules.CloseLinks(_context, timesheet.Id, now);
        await _context.SaveChangesAsync();

        // Approved corrections change what counts, so the lines are recalculated from the new effective set.
        if (!isTimesheetDecision && approve)
            await _payCalculationService.CalculateTimesheet(timesheet.Id);

        return timesheet.ToDetailModel();
    }

    /// <summary>The live link, its timesheet (tracked, with everything the detail model needs) and the approver.</summary>
    private async Task<(DbEntity.ApprovalLink Link, DbEntity.Timesheet Timesheet, DbEntity.AppUser Approver)> Load(string token)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 200)
            throw new EntityNotFoundException(nameof(_context.ApprovalLink));

        var hash = SecureToken.Hash(token);
        var now = _dateService.CurrentDate;

        var link = await _context.ApprovalLink
            .FirstOrDefaultAsync(x => (x.TokenHash == hash || x.ShortCode == token) && x.UsedTimestamp == null && x.ExpiresTimestamp > now);

        if (link is null)
            throw new EntityNotFoundException(nameof(_context.ApprovalLink));

        var timesheet = await _context.Timesheet
            .Include(x => x.Assignment).ThenInclude(x => x.Clinician)
            .Include(x => x.Assignment).ThenInclude(x => x.Facility)
            .Include(x => x.ShiftEntryList)
            .Include(x => x.ExpenseList)
            .AsSplitQuery()
            .FirstAsync(x => x.Id == link.TimesheetId);

        var approver = await _context.AppUser.FirstOrDefaultAsync(x => x.Id == link.ApproverUserId && x.IsActive);
        var stillApprover = await ApproverScope.Covers(_context, link.ApproverUserId, timesheet.Assignment.FacilityId, DateOnly.FromDateTime(now));
        var decidable = timesheet.Status == TimesheetStatusConstants.Submitted || ApprovalRules.HasPendingCorrections(timesheet);

        if (approver is null || !stillApprover || !decidable)
            throw new EntityNotFoundException(nameof(_context.ApprovalLink));

        return (link, timesheet, approver);
    }
}
