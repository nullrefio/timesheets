using Nullref.Timesheets.Infrastructure;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Layouts;

/// <summary>
/// The generic payroll CSV (PLAN.md D10): one row per batch line, for every clinician, with nothing provider-specific.
/// </summary>
/// <remarks>
/// Columns: <c>batch_id, period_start, period_end, pay_date, clinician_id, last_name, first_name, worker_type,
/// line_kind, week_start, description, rate_type, minutes, hours, units, pay_rate, gross_amount, non_taxable</c>.
/// Credits are negative. <c>hours</c> is minutes / 60 to four places. Free text goes through
/// <see cref="CsvFormat.SanitizeText"/>, so a name or description beginning <c>=</c>, <c>+</c>, <c>-</c> or <c>@</c> cannot run as a formula.
/// </remarks>
public sealed class GenericPayrollLayout : IPayrollExportLayout
{
    public string Key => PayrollExportLayouts.Generic;
    public string DisplayName => "Generic CSV";
    public string Description => "Every line of the batch, one row each, with names, rates and amounts. For a spreadsheet or a provider with no ready layout.";
    public WorkerTypeConstants? WorkerType => null;

    private static readonly string[] Columns =
    [
        "batch_id", "period_start", "period_end", "pay_date", "clinician_id", "last_name", "first_name", "worker_type", "line_kind", "week_start",
        "description", "rate_type", "minutes", "hours", "units", "pay_rate", "gross_amount", "non_taxable",
    ];

    public PayrollExportTable Build(PayrollExportContext context)
    {
        var batch = context.Batch;
        var rows = new List<IReadOnlyList<string>>();
        foreach (var line in context.Lines.OrderBy(x => x.SortOrder))
        {
            context.Clinicians.TryGetValue(line.ClinicianId, out var clinician);
            var week = line.TimesheetId is { } id && context.WeekStarts.TryGetValue(id, out var w) ? CsvFormat.Date(w) : string.Empty;

            rows.Add(
            [
                batch.Id.ToString(),
                CsvFormat.Date(batch.PeriodStart),
                CsvFormat.Date(batch.PeriodEnd),
                batch.PayDate is null ? string.Empty : CsvFormat.Date(batch.PayDate.Value),
                line.ClinicianId.ToString(),
                CsvFormat.SanitizeText(clinician?.LastName),
                CsvFormat.SanitizeText(clinician?.FirstName),
                clinician is null ? string.Empty : clinician.WorkerType.ToString(),
                line.Kind.ToString(),
                week,
                CsvFormat.SanitizeText(line.Description),
                line.RateType?.ToString() ?? string.Empty,
                CsvFormat.Number(line.Minutes),
                CsvFormat.Number(line.Minutes / 60m, 4),
                CsvFormat.Number(line.Units, 4),
                CsvFormat.Number(line.PayRate),
                CsvFormat.Number(line.Amount),
                line.NonTaxable ? "true" : "false",
            ]);
        }

        var fileName = $"payroll-{batch.PeriodStart:yyyyMMdd}-{batch.PeriodEnd:yyyyMMdd}-{batch.Id.ToString("N")[..8]}.csv";
        return new PayrollExportTable(fileName, Columns, rows, [], []);
    }
}
