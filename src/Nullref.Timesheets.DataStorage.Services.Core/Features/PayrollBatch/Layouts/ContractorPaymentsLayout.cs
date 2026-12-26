using Nullref.Timesheets.Infrastructure;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Layouts;

/// <summary>
/// Bills for 1099 contractors, in the shape QuickBooks Online's bill import reads: one bill per contractor per batch, one row per
/// bill line. Nothing here is tax withholding; the bookkeeper pays the bills.
/// </summary>
public sealed class ContractorPaymentsLayout : IPayrollExportLayout
{
    public string Key => PayrollExportLayouts.ContractorPayments;
    public string DisplayName => "Contractor bills (QuickBooks)";
    public string Description => "1099 contractors only: one bill per contractor with a row per line, for QuickBooks Online's bill import.";
    public WorkerTypeConstants? WorkerType => WorkerTypeConstants.Contractor1099;

    private static readonly string[] Columns = ["BillNo", "Vendor", "BillDate", "DueDate", "Memo", "Account", "LineDescription", "LineAmount"];

    public PayrollExportTable Build(PayrollExportContext context)
    {
        var problems = new List<string>();
        var warnings = new List<string>();
        var settings = context.Settings;
        var prefix = string.IsNullOrWhiteSpace(settings.BatchIdPrefix) ? PayrollExportDefaults.DefaultBatchIdPrefix : settings.BatchIdPrefix.Trim();
        var contractorAccount = string.IsNullOrWhiteSpace(settings.ContractorAccount) ? PayrollExportDefaults.DefaultContractorAccount : settings.ContractorAccount.Trim();
        var expenseAccount = string.IsNullOrWhiteSpace(settings.ExpenseAccount) ? PayrollExportDefaults.DefaultExpenseAccount : settings.ExpenseAccount.Trim();
        var billDate = CsvFormat.Date(context.Batch.PayDate ?? context.Batch.PeriodEnd);

        var contractors = new List<(DbEntity.Clinician Clinician, List<DbEntity.PayrollBatchLine> Lines)>();
        var skipped = 0;
        foreach (var group in context.Lines.GroupBy(x => x.ClinicianId))
        {
            if (!context.Clinicians.TryGetValue(group.Key, out var clinician))
            {
                problems.Add($"A line belongs to a clinician who no longer exists ({group.Key}).");
                continue;
            }

            if (clinician.WorkerType != WorkerTypeConstants.Contractor1099)
            {
                skipped += group.Count();
                continue;
            }

            contractors.Add((clinician, group.OrderBy(x => x.SortOrder).ToList()));
        }

        if (skipped > 0)
            warnings.Add($"{skipped} line{(skipped == 1 ? "" : "s")} for W-2 employees are not in this file; they go to payroll.");
        if (contractors.Count == 0 && problems.Count == 0)
            problems.Add("There are no 1099 lines in this batch.");

        var rows = new List<IReadOnlyList<string>>();
        var number = 0;
        foreach (var (clinician, lines) in contractors.OrderBy(x => x.Clinician.LastName, StringComparer.Ordinal).ThenBy(x => x.Clinician.FirstName, StringComparer.Ordinal))
        {
            number++;
            var billNo = $"{prefix}-{context.Batch.PeriodEnd:yyyyMMdd}-{number:000}";
            foreach (var line in lines)
            {
                var week = line.TimesheetId is { } id && context.WeekStarts.TryGetValue(id, out var w) ? CsvFormat.Date(w) : null;
                var assignment = line.AssignmentId is { } a ? context.AssignmentLabels.GetValueOrDefault(a) : null;
                var memo = string.Join("; ", new[] { week is null ? null : $"Week of {week}", assignment }.Where(x => !string.IsNullOrEmpty(x)));
                rows.Add(
                [
                    CsvFormat.SanitizeText(billNo),
                    CsvFormat.SanitizeText($"{clinician.FirstName} {clinician.LastName}"),
                    billDate,
                    billDate,
                    CsvFormat.SanitizeText(memo),
                    CsvFormat.SanitizeText(line.ExpenseId is null ? contractorAccount : expenseAccount),
                    CsvFormat.SanitizeText(line.Description),
                    CsvFormat.Number(line.Amount),
                ]);
            }
        }

        // TODO(next-phase): QuickBooks Online's bill import accepts more columns (terms, location, tax code, class); only the ones above are written.
        var fileName = $"contractor-bills-{context.Batch.PeriodStart:yyyyMMdd}-{context.Batch.PeriodEnd:yyyyMMdd}.csv";
        return new PayrollExportTable(fileName, Columns, rows, problems, warnings);
    }
}
