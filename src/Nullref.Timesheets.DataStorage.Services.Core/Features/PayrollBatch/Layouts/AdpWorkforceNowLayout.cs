using Nullref.Timesheets.Infrastructure;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Layouts;

/// <summary>
/// ADP Workforce Now payroll data import ("EPI") for W-2 clinicians: one row per employee per batch. See <c>docs/payroll-layouts.md</c>
/// for the columns and where each came from.
/// </summary>
/// <remarks>
/// Regular and overtime hours have columns of their own. Double time, holiday, on-call and call-back hours go in the coded-hours
/// pairs (<c>Hours 3</c>, <c>Hours 4</c>); flat pay, stipends and expense reimbursements go in the coded-earnings triples
/// (<c>Earnings 3</c> to <c>Earnings 5</c>). A clinician with more distinct codes than those columns hold gets a continuation row:
/// the same company, batch and file number, with no regular or overtime hours, carrying the next codes. The warning list names them.
/// </remarks>
public sealed class AdpWorkforceNowLayout : IPayrollExportLayout
{
    internal const int HoursSlots = 2;
    internal const int EarningsSlots = 3;

    public string Key => PayrollExportLayouts.AdpWorkforceNow;
    public string DisplayName => "ADP Workforce Now";
    public string Description => "W-2 clinicians only, one row each, as ADP's paydata import file: regular and overtime hours, coded hours and coded earnings. Needs each clinician's ADP file number.";
    public WorkerTypeConstants? WorkerType => WorkerTypeConstants.W2;

    private static readonly string[] Columns =
    [
        "Co Code", "Batch ID", "File #", "Employee Name", "Temp Rate", "Reg Hours", "O/T Hours",
        "Hours 3 Code", "Hours 3 Amount", "Hours 4 Code", "Hours 4 Amount",
        "Earnings 3 Code", "Earnings 3 Amount", "Earnings 4 Code", "Earnings 4 Amount", "Earnings 5 Code", "Earnings 5 Amount",
    ];

    public PayrollExportTable Build(PayrollExportContext context)
    {
        var problems = new List<string>();
        var warnings = new List<string>();
        var settings = context.Settings;

        if (!System.Text.RegularExpressions.Regex.IsMatch(settings.CompanyCode, "^[A-Za-z0-9]{2,3}$"))
            problems.Add("The ADP company code is not set. Enter it under Payroll settings (two or three letters or digits).");

        var w2 = new List<(DbEntity.Clinician Clinician, List<DbEntity.PayrollBatchLine> Lines)>();
        var skipped = new SortedSet<string>(StringComparer.Ordinal);
        var skippedLines = 0;
        foreach (var group in context.Lines.GroupBy(x => x.ClinicianId))
        {
            if (!context.Clinicians.TryGetValue(group.Key, out var clinician))
            {
                problems.Add($"A line belongs to a clinician who no longer exists ({group.Key}).");
                continue;
            }

            if (clinician.WorkerType != WorkerTypeConstants.W2)
            {
                skipped.Add(PayrollExportLayouts.Name(clinician));
                skippedLines += group.Count();
                continue;
            }

            w2.Add((clinician, group.OrderBy(x => x.SortOrder).ToList()));
        }

        if (skippedLines > 0)
            warnings.Add($"{skippedLines} line{(skippedLines == 1 ? "" : "s")} for 1099 contractors ({string.Join("; ", skipped)}) are not in this file. Use the contractor payments layout for them.");
        if (w2.Count == 0 && problems.Count == 0)
            problems.Add("There are no W-2 lines in this batch.");

        var missingFile = w2.Where(x => string.IsNullOrWhiteSpace(x.Clinician.PayrollFileNumber)).Select(x => PayrollExportLayouts.Name(x.Clinician)).Distinct().Order().ToList();
        if (missingFile.Count > 0)
            problems.Add($"No ADP file number for: {string.Join("; ", missingFile)}. Enter them under Payroll settings.");

        var batchId = BatchId(context);
        var rows = new List<IReadOnlyList<string>>();
        var missingCodes = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var (clinician, lines) in w2.OrderBy(x => x.Clinician.LastName, StringComparer.Ordinal).ThenBy(x => x.Clinician.FirstName, StringComparer.Ordinal))
        {
            var regular = 0;
            var overtime = 0;
            var hours = new SortedDictionary<string, decimal>(StringComparer.Ordinal);
            var earnings = new SortedDictionary<string, decimal>(StringComparer.Ordinal);

            foreach (var line in lines)
            {
                if (line.RateType == RateTypeConstants.Regular) { regular += line.Minutes; continue; }
                if (line.RateType == RateTypeConstants.Overtime) { overtime += line.Minutes; continue; }

                var key = PayrollExportDefaults.KeyFor(line, context.ExpenseTypes);
                var definition = key is null ? null : PayrollExportDefaults.Find(key);
                if (definition is null)
                {
                    problems.Add($"{PayrollExportLayouts.Name(clinician)}: a line ({line.Description}) is not a kind of pay this layout has a code for.");
                    continue;
                }

                var code = context.Settings.Codes.GetValueOrDefault(definition.Key, string.Empty);
                if (string.IsNullOrWhiteSpace(code))
                {
                    missingCodes.Add(definition.Label);
                    continue;
                }

                var target = definition.Slot == PayrollCodeSlotConstants.Hours ? hours : earnings;
                target[code] = target.GetValueOrDefault(code) + (definition.Slot == PayrollCodeSlotConstants.Hours ? line.Minutes / 60m : line.Amount);
            }

            var rowCount = Math.Max(1, Math.Max((hours.Count + HoursSlots - 1) / HoursSlots, (earnings.Count + EarningsSlots - 1) / EarningsSlots));
            if (rowCount > 1)
                warnings.Add($"{PayrollExportLayouts.Name(clinician)} takes {rowCount} rows: the file holds {HoursSlots} coded hours and {EarningsSlots} coded earnings per row.");

            var regularRates = lines.Where(x => x.RateType == RateTypeConstants.Regular && x.Minutes > 0).Select(x => x.PayRate).Distinct().ToList();
            if (regularRates.Count > 1)
                warnings.Add($"{PayrollExportLayouts.Name(clinician)} has more than one regular pay rate in this batch; the file leaves the rate blank and ADP pays the employee's own rate.");

            var hoursList = hours.Select(x => (x.Key, x.Value)).ToList();
            var earningsList = earnings.Select(x => (x.Key, x.Value)).ToList();
            for (var n = 0; n < rowCount; n++)
            {
                var first = n == 0;
                var row = new List<string>
                {
                    CsvFormat.SanitizeText(settings.CompanyCode.Trim().ToUpperInvariant()),
                    CsvFormat.SanitizeText(batchId),
                    CsvFormat.SanitizeText(clinician.PayrollFileNumber?.Trim()),
                    CsvFormat.SanitizeText(PayrollExportLayouts.Name(clinician)),
                    first && regularRates.Count == 1 ? CsvFormat.Number(regularRates[0]) : string.Empty,
                    first && regular != 0 ? PayrollExportLayouts.Hours(regular) : string.Empty,
                    first && overtime != 0 ? PayrollExportLayouts.Hours(overtime) : string.Empty,
                };
                foreach (var pair in Pad(hoursList.Skip(n * HoursSlots), HoursSlots))
                {
                    row.Add(CsvFormat.SanitizeText(pair.Code));
                    row.Add(pair.Value is null ? string.Empty : CsvFormat.Number(pair.Value.Value));
                }

                foreach (var pair in Pad(earningsList.Skip(n * EarningsSlots), EarningsSlots))
                {
                    row.Add(CsvFormat.SanitizeText(pair.Code));
                    row.Add(pair.Value is null ? string.Empty : CsvFormat.Number(pair.Value.Value));
                }

                rows.Add(row);
            }
        }

        if (missingCodes.Count > 0)
            problems.Add($"No ADP code for: {string.Join("; ", missingCodes)}. Enter them under Payroll settings.");

        // TODO(next-phase): that ADP adds together the rows that share a file number (continuation rows), and ADP's column limits (two coded-hours pairs, three coded-earnings pairs) and the Batch ID length are taken from public
        // integration guides, not from the customer's own ADP template; confirm them against the template ADP gives the customer.
        return new PayrollExportTable(FileName(settings.CompanyCode), Columns, rows, problems, warnings);
    }

    /// <summary>ADP names a single paydata file <c>PR</c> + company code + <c>EPI.csv</c>; a two-character company code is padded with an underscore.</summary>
    internal static string FileName(string companyCode) => $"PR{(string.IsNullOrWhiteSpace(companyCode) ? "___" : companyCode.Trim().ToUpperInvariant().PadRight(3, '_'))}EPI.csv";

    /// <summary>The prefix and the last day of the period, <c>TS1018</c>, kept short because ADP limits the field.</summary>
    internal static string BatchId(PayrollExportContext context)
    {
        var prefix = string.IsNullOrWhiteSpace(context.Settings.BatchIdPrefix) ? PayrollExportDefaults.DefaultBatchIdPrefix : context.Settings.BatchIdPrefix.Trim();
        return $"{prefix}{context.Batch.PeriodEnd:MMdd}";
    }

    private static IEnumerable<(string? Code, decimal? Value)> Pad(IEnumerable<(string Key, decimal Value)> items, int slots)
    {
        var taken = items.Take(slots).Select(x => ((string?)x.Key, (decimal?)x.Value)).ToList();
        while (taken.Count < slots)
            taken.Add((null, null));
        return taken;
    }
}
