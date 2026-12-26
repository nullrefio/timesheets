using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Audit.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Utilities;

/// <summary>
/// Works out "where did this come from" for one invoice line: the timesheet and its shifts, the rate card line that priced it, the overtime rule
/// behind a premium line, and who approved and signed. It reads what is stored now, so a rate card edited since the invoice was issued shows
/// its current rate beside the rate the line was issued with.
/// </summary>
public static class InvoiceLineSources
{
    public static async Task<InvoiceLineSourceModel> Build(DataContext context, DbEntity.InvoiceLine line, bool includeAddress)
    {
        var model = new InvoiceLineSourceModel
        {
            InvoiceId = line.InvoiceId,
            InvoiceLineId = line.Id,
            Kind = line.Kind,
            Description = line.Description,
            Amount = line.Amount,
            TimesheetId = line.TimesheetId,
            AssignmentId = line.AssignmentId,
        };

        if (line.TimesheetId is null)
        {
            model.Note = "This line is not tied to one timesheet.";
            return model;
        }

        var timesheet = await context.Timesheet.AsNoTracking()
            .Include(x => x.Assignment).ThenInclude(x => x.Clinician)
            .Include(x => x.Assignment).ThenInclude(x => x.Facility)
            .FirstOrDefaultAsync(x => x.Id == line.TimesheetId);

        if (timesheet is null)
        {
            model.Note = "The timesheet behind this line is no longer available.";
            return model;
        }

        var assignment = timesheet.Assignment;
        var zone = NodaTime.DateTimeZoneProviders.Tzdb.GetZoneOrNull(assignment.Facility.TimeZoneId) ?? DateTimeZone.Utc;
        model.AssignmentId = assignment.Id;
        model.ClinicianName = $"{assignment.Clinician.FirstName} {assignment.Clinician.LastName}".Trim();
        model.FacilityName = assignment.Facility.Name;
        model.WeekStart = LocalDate.FromDateOnly(timesheet.WeekStart);
        model.OvertimeRule = assignment.OvertimeRule;
        model.OvertimeRuleDescription = AuditText.Describe(assignment.OvertimeRule);

        switch (line.Kind)
        {
            case InvoiceLineKindConstants.Time:
                await FillTime(context, model, line, timesheet, zone);
                break;
            case InvoiceLineKindConstants.Expense:
                await FillExpense(context, model, line);
                break;
            default:
                model.Note = "A correction to time that was already invoiced: the difference between what was billed before and what the approved timesheet says now.";
                await FillTime(context, model, line, timesheet, zone);
                break;
        }

        await FillApproval(context, model, timesheet, includeAddress);
        return model;
    }

    private static async Task FillTime(DataContext context, InvoiceLineSourceModel model, DbEntity.InvoiceLine line, DbEntity.Timesheet timesheet, DateTimeZone zone)
    {
        var all = await context.ShiftEntry.AsNoTracking().Where(x => x.TimesheetId == timesheet.Id).ToListAsync();

        model.Shifts = all.Effective().OrderBy(x => x.StartTimestamp).Select(x => new InvoiceLineSourceShiftModel
        {
            Start = FacilityCalendar.ToLocal(FacilityCalendar.FromUtc(x.StartTimestamp), zone),
            End = FacilityCalendar.ToLocal(FacilityCalendar.FromUtc(x.EndTimestamp), zone),
            UnpaidBreakMinutes = x.UnpaidBreakMinutes,
            PaidMinutes = FacilityCalendar.PaidMinutes(x.StartTimestamp, x.EndTimestamp, x.UnpaidBreakMinutes),
            ShiftType = x.ShiftType,
            Unit = x.Unit,
            IsCorrection = x.AdjustsEntryId != null,
        }).ToList();

        if (line.RateType is not { } rateType)
            return;

        var card = await context.RateCard.AsNoTracking()
            .Include(x => x.RateLineList)
            .Where(x => x.AssignmentId == timesheet.AssignmentId && x.EffectiveFrom <= timesheet.WeekStart
                && (x.EffectiveTo == null || x.EffectiveTo >= timesheet.WeekStart) && x.RateLineList.Any(l => l.RateType == rateType))
            .OrderByDescending(x => x.EffectiveFrom)
            .FirstOrDefaultAsync();

        if (card is not null)
        {
            model.Rate = new InvoiceLineSourceRateModel
            {
                RateType = rateType,
                RateCardName = card.Name,
                EffectiveFrom = LocalDate.FromDateOnly(card.EffectiveFrom),
                EffectiveTo = card.EffectiveTo is null ? null : LocalDate.FromDateOnly(card.EffectiveTo.Value),
                CardBillRate = card.RateLineList.First(x => x.RateType == rateType).BillRate,
            };
        }

        model.RuleApplied = rateType switch
        {
            RateTypeConstants.Overtime or RateTypeConstants.DoubleTime
                => $"Overtime rule {AuditText.Enum(timesheet.Assignment.OvertimeRule)}: {AuditText.Describe(timesheet.Assignment.OvertimeRule)}",
            RateTypeConstants.Holiday => "Worked on a day the facility lists as a holiday.",
            RateTypeConstants.OnCall or RateTypeConstants.CallBack => "On-call time as recorded on the timesheet.",
            _ => null,
        };
    }

    private static async Task FillExpense(DataContext context, InvoiceLineSourceModel model, DbEntity.InvoiceLine line)
    {
        if (line.ExpenseId is null)
            return;

        var expense = await context.Expense.AsNoTracking()
            .Include(x => x.ExpenseReceiptList)
            .FirstOrDefaultAsync(x => x.Id == line.ExpenseId);

        if (expense is null)
            return;

        model.Expense = new InvoiceLineSourceExpenseModel
        {
            ExpenseType = expense.ExpenseType,
            ExpenseDate = LocalDate.FromDateOnly(expense.ExpenseDate),
            Description = expense.Description,
            BillAmount = expense.BillAmount,
            ReceiptCount = expense.ExpenseReceiptList.Count,
        };
    }

    private static async Task FillApproval(DataContext context, InvoiceLineSourceModel model, DbEntity.Timesheet timesheet, bool includeAddress)
    {
        var approved = await context.ApprovalEvent.AsNoTracking()
            .Where(x => x.TimesheetId == timesheet.Id && x.EventType == ApprovalEventTypeConstants.Approved)
            .OrderByDescending(x => x.OccurredTimestamp)
            .FirstOrDefaultAsync();
        var signatures = await context.TimesheetAttestation.AsNoTracking()
            .Where(x => x.TimesheetId == timesheet.Id)
            .OrderByDescending(x => x.AttestedTimestamp)
            .ToListAsync();

        var clinician = signatures.FirstOrDefault(x => x.Role == AttestationRoleConstants.Clinician);
        var approver = signatures.FirstOrDefault(x => x.Role == AttestationRoleConstants.Approver);

        model.Approval = new InvoiceLineSourceApprovalModel
        {
            ClinicianSignedName = clinician?.TypedName ?? string.Empty,
            ClinicianSignedUtc = clinician is null ? null : clinician.AttestedTimestamp.ToLocalDateTime(),
            ApprovedByName = approved?.ActorName,
            ApprovedUtc = approved is null ? null : approved.OccurredTimestamp.ToLocalDateTime(),
            ApprovedViaLink = approved?.ViaApprovalLink ?? false,
            ApproverSignedName = approver is { WasTyped: true } ? approver.TypedName : null,
            ApproverIpAddress = includeAddress ? approver?.IpAddress : null,
        };
    }
}
