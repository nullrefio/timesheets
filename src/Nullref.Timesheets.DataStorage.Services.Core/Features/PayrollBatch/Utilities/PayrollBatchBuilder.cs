using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Utilities;
using Nullref.Timesheets.Infrastructure.PayEngine;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Utilities;

/// <summary>What a batch would contain right now: its lines and the timesheets that exporting it would lock into it.</summary>
public sealed record BuiltPayrollBatch(List<DbEntity.PayrollBatchLine> Lines, List<Guid> TimesheetIdsToLock);

/// <summary>
/// Works out the lines of a payroll batch from the stored calculation: approved (or already invoiced) timesheets for
/// weeks in the period that are in no batch yet, their expenses as reimbursements, and credit or debit lines for
/// corrections to timesheets that an exported batch already paid (PLAN.md D7, <c>docs/pay-rules.md</c> section 6).
/// Pure reads; nothing is saved. Gross amounts only.
/// </summary>
/// <remarks>
/// The lines of exported batches are the pay ledger. A timesheet belongs to the batch that first paid it; later
/// corrections appear as adjustment lines in whichever batch is exported next and do not move the timesheet.
/// </remarks>
public static class PayrollBatchBuilder
{
    public static async Task<BuiltPayrollBatch> Build(DataContext context, DateOnly start, DateOnly end)
    {
        var timesheets = await context.Timesheet
            .AsNoTracking()
            .Include(x => x.Assignment).ThenInclude(x => x.Clinician)
            .Where(x => (x.Status == TimesheetStatusConstants.Approved || x.Status == TimesheetStatusConstants.Invoiced)
                && x.PayrollBatchId == null && x.WeekStart >= start && x.WeekStart <= end)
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
            .OrderBy(x => x.ExpenseDate).ThenBy(x => x.Description)
            .ToList();

        var lines = new List<DbEntity.PayrollBatchLine>();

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
                lines.Add(new DbEntity.PayrollBatchLine
                {
                    Kind = PayrollLineKindConstants.Time,
                    TimesheetId = timesheet.Id,
                    ClinicianId = clinician.Id,
                    AssignmentId = timesheet.AssignmentId,
                    Description = Truncate($"{who}, week of {week}: {line.RateType}"),
                    RateType = line.RateType,
                    Minutes = line.Minutes,
                    Units = line.Units,
                    PayRate = line.PayRate,
                    Amount = line.PayAmount,
                    NonTaxable = PayCalculator.IsNonTaxable(line.RateType),
                });
            }

            foreach (var expense in expenses.Where(x => x.TimesheetId == timesheet.Id))
            {
                lines.Add(new DbEntity.PayrollBatchLine
                {
                    Kind = PayrollLineKindConstants.Expense,
                    TimesheetId = timesheet.Id,
                    ClinicianId = clinician.Id,
                    AssignmentId = timesheet.AssignmentId,
                    ExpenseId = expense.Id,
                    Description = Truncate($"{who}, {expense.ExpenseType} reimbursement: {expense.Description}"),
                    Amount = expense.PayAmount,
                });
            }
        }

        lines.AddRange(await Adjustments(context));

        var order = 0;
        foreach (var line in lines)
            line.SortOrder = order++;

        return new BuiltPayrollBatch(lines, ids);
    }

    /// <summary>Credit and debit lines for paid timesheets whose approved corrections are not yet in any exported batch.</summary>
    private static async Task<List<DbEntity.PayrollBatchLine>> Adjustments(DataContext context)
    {
        var paid = await context.Timesheet
            .AsNoTracking()
            .Include(x => x.Assignment).ThenInclude(x => x.Clinician)
            .Where(x => x.PayrollBatchId != null
                && (x.ShiftEntryList.Any(e => e.CorrectionStatus == CorrectionStatusConstants.Approved)
                    || x.ExpenseList.Any(e => e.CorrectionStatus == CorrectionStatusConstants.Approved)))
            .OrderBy(x => x.Assignment.Clinician.LastName).ThenBy(x => x.Assignment.Clinician.FirstName).ThenBy(x => x.WeekStart)
            .ToListAsync();

        var result = new List<DbEntity.PayrollBatchLine>();
        if (paid.Count == 0)
            return result;

        var ids = paid.Select(x => x.Id).ToList();

        var current = await context.CalculatedLine
            .AsNoTracking()
            .Where(x => ids.Contains(x.TimesheetId))
            .ToListAsync();

        var ledger = await context.PayrollBatchLine
            .AsNoTracking()
            .Where(x => x.TimesheetId != null && ids.Contains(x.TimesheetId.Value) && x.RateType != null
                && (x.Kind == PayrollLineKindConstants.Time || x.Kind == PayrollLineKindConstants.Adjustment)
                && x.PayrollBatch.Status == PayrollBatchStatusConstants.Exported)
            .ToListAsync();

        foreach (var timesheet in paid)
        {
            var clinician = timesheet.Assignment.Clinician;
            var who = $"{clinician.FirstName} {clinician.LastName}";

            var delta = LedgerDelta.Compute(
                current.Where(x => x.TimesheetId == timesheet.Id).Select(x => new LedgerEntry(x.RateType, x.PayRate, x.Minutes, x.Units, x.PayAmount)),
                ledger.Where(x => x.TimesheetId == timesheet.Id).Select(x => new LedgerEntry(x.RateType!.Value, x.PayRate, x.Minutes, x.Units, x.Amount)));

            foreach (var entry in delta)
            {
                result.Add(new DbEntity.PayrollBatchLine
                {
                    Kind = PayrollLineKindConstants.Adjustment,
                    TimesheetId = timesheet.Id,
                    ClinicianId = clinician.Id,
                    AssignmentId = timesheet.AssignmentId,
                    Description = Truncate($"{(entry.Amount < 0 ? "Credit" : "Debit")} for correction, {who}, week of {WeekText(timesheet.WeekStart)}: {entry.RateType}"),
                    RateType = entry.RateType,
                    Minutes = entry.Minutes,
                    Units = entry.Units,
                    PayRate = entry.Rate,
                    Amount = entry.Amount,
                    NonTaxable = PayCalculator.IsNonTaxable(entry.RateType),
                });
            }
        }

        result.AddRange(await ExpenseAdjustments(context, paid));

        return result;
    }

    /// <summary>Adjustment lines for reimbursements that were corrected after they were paid.</summary>
    private static async Task<List<DbEntity.PayrollBatchLine>> ExpenseAdjustments(DataContext context, List<DbEntity.Timesheet> paid)
    {
        var ids = paid.Select(x => x.Id).ToList();

        var expenses = await context.Expense.AsNoTracking().Where(x => ids.Contains(x.TimesheetId)).ToListAsync();

        var ledger = await context.PayrollBatchLine
            .AsNoTracking()
            .Where(x => x.TimesheetId != null && ids.Contains(x.TimesheetId.Value) && x.ExpenseId != null
                && (x.Kind == PayrollLineKindConstants.Expense || x.Kind == PayrollLineKindConstants.Adjustment)
                && x.PayrollBatch.Status == PayrollBatchStatusConstants.Exported)
            .Select(x => new { x.ExpenseId, x.Amount })
            .ToListAsync();

        var result = new List<DbEntity.PayrollBatchLine>();
        foreach (var timesheet in paid)
        {
            var clinician = timesheet.Assignment.Clinician;
            var who = $"{clinician.FirstName} {clinician.LastName}";
            var own = expenses.Where(x => x.TimesheetId == timesheet.Id).ToList();
            if (own.Count == 0)
                continue;

            var ownIds = own.Select(x => x.Id).ToHashSet();
            var adjustments = ExpenseLedger.Compute(
                own, x => x.PayAmount,
                ledger.Where(x => ownIds.Contains(x.ExpenseId!.Value)).Select(x => (x.ExpenseId!.Value, x.Amount)));

            foreach (var adjustment in adjustments)
            {
                result.Add(new DbEntity.PayrollBatchLine
                {
                    Kind = PayrollLineKindConstants.Adjustment,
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
    public static string Signature(DbEntity.PayrollBatchLine line)
        => string.Join('|', line.Kind, line.TimesheetId, line.ExpenseId, line.RateType, line.Minutes,
            line.Units.ToString(System.Globalization.CultureInfo.InvariantCulture),
            line.PayRate.ToString(System.Globalization.CultureInfo.InvariantCulture),
            line.Amount.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private static string WeekText(DateOnly weekStart)
        => weekStart.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static string Truncate(string text)
        => text.Length <= DbEntity.PayrollBatchLine.MaxLengthValues.Description ? text : text[..DbEntity.PayrollBatchLine.MaxLengthValues.Description];
}
