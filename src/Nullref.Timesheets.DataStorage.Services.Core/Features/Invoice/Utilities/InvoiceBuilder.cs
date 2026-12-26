using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Utilities;
using Nullref.Timesheets.Infrastructure.PayEngine;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Utilities;

/// <summary>What a draft would contain right now: its lines and the timesheets that issuing it would lock.</summary>
public sealed record BuiltInvoice(List<DbEntity.InvoiceLine> Lines, List<Guid> TimesheetIdsToLock);

/// <summary>
/// Works out the lines of an invoice for a facility and period from the stored calculation: approved,
/// uninvoiced timesheets, their billable expenses, and credit or debit lines for corrections to timesheets
/// that were invoiced earlier (PLAN.md D7, <c>docs/pay-rules.md</c> section 6). Pure reads; nothing is saved.
/// </summary>
/// <remarks>
/// The invoice lines of issued invoices are the ledger. A correction line is the difference between what a
/// timesheet is now worth and the sum of the ledger lines already issued for it, so each correction is billed
/// exactly once however many invoices come after it.
/// </remarks>
public static class InvoiceBuilder
{
    public static async Task<BuiltInvoice> Build(DataContext context, Guid facilityId, DateOnly start, DateOnly end)
    {
        var timesheets = await context.Timesheet
            .AsNoTracking()
            .Include(x => x.Assignment).ThenInclude(x => x.Clinician)
            .Where(x => x.Status == TimesheetStatusConstants.Approved && x.InvoiceId == null
                && x.Assignment.FacilityId == facilityId && x.WeekStart >= start && x.WeekStart <= end)
            .OrderBy(x => x.Assignment.Clinician.LastName).ThenBy(x => x.Assignment.Clinician.FirstName).ThenBy(x => x.WeekStart)
            .ToListAsync();

        var ids = timesheets.Select(x => x.Id).ToList();

        var calculated = await context.CalculatedLine
            .AsNoTracking()
            .Where(x => ids.Contains(x.TimesheetId))
            .OrderBy(x => x.SortOrder)
            .ToListAsync();

        // Only the expenses that count now: a pending or rejected correction is ignored, an approved one replaces what it adjusts.
        var expenses = DerivedTotals.EffectiveExpenses(await context.Expense
                .AsNoTracking()
                .Where(x => ids.Contains(x.TimesheetId))
                .ToListAsync())
            .Where(x => x.IsBillable)
            .OrderBy(x => x.ExpenseDate).ThenBy(x => x.Description)
            .ToList();

        var lines = new List<DbEntity.InvoiceLine>();

        foreach (var timesheet in timesheets)
        {
            var clinician = timesheet.Assignment.Clinician;
            var who = $"{clinician.FirstName} {clinician.LastName}";
            var week = WeekText(timesheet.WeekStart);

            var timeLines = calculated.Where(x => x.TimesheetId == timesheet.Id).ToList();
            if (timeLines.Count == 0)
                throw new RequestValidationException("TimesheetId", $"The timesheet for {who}, week of {week}, has not been priced. Re-approve it first.");

            foreach (var line in timeLines)
            {
                lines.Add(new DbEntity.InvoiceLine
                {
                    Kind = InvoiceLineKindConstants.Time,
                    TimesheetId = timesheet.Id,
                    ClinicianId = clinician.Id,
                    AssignmentId = timesheet.AssignmentId,
                    Description = $"{who}, week of {week}: {line.RateType}",
                    RateType = line.RateType,
                    Minutes = line.Minutes,
                    Units = line.Units,
                    BillRate = line.BillRate,
                    Amount = line.BillAmount,
                });
            }

            foreach (var expense in expenses.Where(x => x.TimesheetId == timesheet.Id))
            {
                lines.Add(new DbEntity.InvoiceLine
                {
                    Kind = InvoiceLineKindConstants.Expense,
                    TimesheetId = timesheet.Id,
                    ClinicianId = clinician.Id,
                    AssignmentId = timesheet.AssignmentId,
                    ExpenseId = expense.Id,
                    Description = Truncate($"{who}, {expense.ExpenseType}: {expense.Description}"),
                    Amount = expense.BillAmount,
                });
            }
        }

        lines.AddRange(await Adjustments(context, facilityId));

        var order = 0;
        foreach (var line in lines)
            line.SortOrder = order++;

        return new BuiltInvoice(lines, ids);
    }

    /// <summary>Credit and debit lines for invoiced timesheets of the facility whose approved corrections are not yet billed.</summary>
    private static async Task<List<DbEntity.InvoiceLine>> Adjustments(DataContext context, Guid facilityId)
    {
        var invoiced = await context.Timesheet
            .AsNoTracking()
            .Include(x => x.Assignment).ThenInclude(x => x.Clinician)
            .Where(x => x.Status == TimesheetStatusConstants.Invoiced && x.Assignment.FacilityId == facilityId
                && (x.ShiftEntryList.Any(e => e.CorrectionStatus == CorrectionStatusConstants.Approved)
                    || x.ExpenseList.Any(e => e.CorrectionStatus == CorrectionStatusConstants.Approved)))
            .OrderBy(x => x.Assignment.Clinician.LastName).ThenBy(x => x.Assignment.Clinician.FirstName).ThenBy(x => x.WeekStart)
            .ToListAsync();

        var result = new List<DbEntity.InvoiceLine>();
        if (invoiced.Count == 0)
            return result;

        var ids = invoiced.Select(x => x.Id).ToList();

        var current = await context.CalculatedLine
            .AsNoTracking()
            .Where(x => ids.Contains(x.TimesheetId))
            .ToListAsync();

        var ledger = await context.InvoiceLine
            .AsNoTracking()
            .Where(x => x.TimesheetId != null && ids.Contains(x.TimesheetId.Value) && x.RateType != null
                && (x.Kind == InvoiceLineKindConstants.Time || x.Kind == InvoiceLineKindConstants.Adjustment)
                && (x.Invoice.Status == InvoiceStatusConstants.Issued || x.Invoice.Status == InvoiceStatusConstants.Paid))
            .ToListAsync();

        foreach (var timesheet in invoiced)
        {
            var clinician = timesheet.Assignment.Clinician;
            var who = $"{clinician.FirstName} {clinician.LastName}";

            var delta = LedgerDelta.Compute(
                current.Where(x => x.TimesheetId == timesheet.Id).Select(x => new LedgerEntry(x.RateType, x.BillRate, x.Minutes, x.Units, x.BillAmount)),
                ledger.Where(x => x.TimesheetId == timesheet.Id).Select(x => new LedgerEntry(x.RateType!.Value, x.BillRate, x.Minutes, x.Units, x.Amount)));

            foreach (var entry in delta)
            {
                result.Add(new DbEntity.InvoiceLine
                {
                    Kind = InvoiceLineKindConstants.Adjustment,
                    TimesheetId = timesheet.Id,
                    ClinicianId = clinician.Id,
                    AssignmentId = timesheet.AssignmentId,
                    Description = $"{(entry.Amount < 0 ? "Credit" : "Debit")} for correction, {who}, week of {WeekText(timesheet.WeekStart)}: {entry.RateType}",
                    RateType = entry.RateType,
                    Minutes = entry.Minutes,
                    Units = entry.Units,
                    BillRate = entry.Rate,
                    Amount = entry.Amount,
                });
            }
        }

        result.AddRange(await ExpenseAdjustments(context, invoiced));

        return result;
    }

    /// <summary>Credit and debit lines for billable expenses that were corrected after they were invoiced.</summary>
    private static async Task<List<DbEntity.InvoiceLine>> ExpenseAdjustments(DataContext context, List<DbEntity.Timesheet> invoiced)
    {
        var ids = invoiced.Select(x => x.Id).ToList();

        var expenses = await context.Expense.AsNoTracking().Where(x => ids.Contains(x.TimesheetId)).ToListAsync();

        var ledger = await context.InvoiceLine
            .AsNoTracking()
            .Where(x => x.TimesheetId != null && ids.Contains(x.TimesheetId.Value) && x.ExpenseId != null
                && (x.Kind == InvoiceLineKindConstants.Expense || x.Kind == InvoiceLineKindConstants.Adjustment)
                && (x.Invoice.Status == InvoiceStatusConstants.Issued || x.Invoice.Status == InvoiceStatusConstants.Paid))
            .Select(x => new { x.ExpenseId, x.Amount })
            .ToListAsync();

        var result = new List<DbEntity.InvoiceLine>();
        foreach (var timesheet in invoiced)
        {
            var clinician = timesheet.Assignment.Clinician;
            var who = $"{clinician.FirstName} {clinician.LastName}";
            var own = expenses.Where(x => x.TimesheetId == timesheet.Id).ToList();
            if (own.Count == 0)
                continue;

            var ownIds = own.Select(x => x.Id).ToHashSet();
            var adjustments = ExpenseLedger.Compute(
                own, x => x.IsBillable ? x.BillAmount : 0m,
                ledger.Where(x => ownIds.Contains(x.ExpenseId!.Value)).Select(x => (x.ExpenseId!.Value, x.Amount)));

            foreach (var adjustment in adjustments)
            {
                result.Add(new DbEntity.InvoiceLine
                {
                    Kind = InvoiceLineKindConstants.Adjustment,
                    TimesheetId = timesheet.Id,
                    ClinicianId = clinician.Id,
                    AssignmentId = timesheet.AssignmentId,
                    ExpenseId = adjustment.ExpenseId,
                    Description = Truncate($"{(adjustment.Amount < 0 ? "Credit" : "Debit")} for correction, {who}, week of {WeekText(timesheet.WeekStart)}: {adjustment.Description}"),
                    Amount = adjustment.Amount,
                });
            }
        }

        return result;
    }

    /// <summary>A comparable form of a line, for checking that a draft still matches what would be built now.</summary>
    public static string Signature(DbEntity.InvoiceLine line)
        => string.Join('|', line.Kind, line.TimesheetId, line.ExpenseId, line.RateType, line.Minutes,
            line.Units.ToString(System.Globalization.CultureInfo.InvariantCulture),
            line.BillRate.ToString(System.Globalization.CultureInfo.InvariantCulture),
            line.Amount.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private static string WeekText(DateOnly weekStart)
        => weekStart.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static string Truncate(string text)
        => text.Length <= DbEntity.InvoiceLine.MaxLengthValues.Description ? text : text[..DbEntity.InvoiceLine.MaxLengthValues.Description];
}
