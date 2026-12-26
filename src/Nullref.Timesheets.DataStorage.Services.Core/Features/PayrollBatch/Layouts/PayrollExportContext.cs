using Nullref.Timesheets.Infrastructure;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Layouts;

/// <summary>The settings a layout reads, with the built-in values already filled in where staff have set none.</summary>
public sealed record PayrollExportSettings(
    string CompanyCode,
    string BatchIdPrefix,
    string ContractorAccount,
    string ExpenseAccount,
    IReadOnlyDictionary<string, string> Codes);

/// <summary>Everything a layout needs to write a batch. Plain data, so a layout is a pure function and tests need no database.</summary>
public sealed record PayrollExportContext(
    DbEntity.PayrollBatch Batch,
    IReadOnlyList<DbEntity.PayrollBatchLine> Lines,
    IReadOnlyDictionary<Guid, DbEntity.Clinician> Clinicians,
    IReadOnlyDictionary<Guid, DateOnly> WeekStarts,
    IReadOnlyDictionary<Guid, ExpenseTypeConstants> ExpenseTypes,
    IReadOnlyDictionary<Guid, string> AssignmentLabels,
    PayrollExportSettings Settings);

/// <summary>
/// A layout's output: the file's rows as the file will hold them (text already formula-sanitised, not yet quoted), plus anything
/// that stops it being a good file. A file with <see cref="Problems"/> is never produced; <see cref="Warnings"/> are shown and
/// do not stop it.
/// </summary>
public sealed record PayrollExportTable(
    string FileName,
    IReadOnlyList<string> Columns,
    IReadOnlyList<IReadOnlyList<string>> Rows,
    IReadOnlyList<string> Problems,
    IReadOnlyList<string> Warnings)
{
    public bool CanExport => Problems.Count == 0 && Rows.Count > 0;

    /// <summary>CRLF, UTF-8 with a byte-order mark, a header row; the same shape the generic file has always had.</summary>
    public byte[] ToCsv()
    {
        var text = new System.Text.StringBuilder(CsvFormat.Row(Columns.Select(CsvFormat.Quote).ToArray()));
        foreach (var row in Rows)
            text.Append(CsvFormat.Row(row.Select(CsvFormat.Quote).ToArray()));
        return CsvFormat.ToBytes(text.ToString());
    }
}

/// <summary>One way of writing a payroll batch for a provider. Register new ones in <see cref="PayrollExportLayouts"/>.</summary>
public interface IPayrollExportLayout
{
    /// <summary>Stable name used in the API and in saved links.</summary>
    string Key { get; }

    string DisplayName { get; }

    /// <summary>One or two sentences for the layout picker.</summary>
    string Description { get; }

    /// <summary>The clinicians this layout covers; null means all.</summary>
    WorkerTypeConstants? WorkerType { get; }

    PayrollExportTable Build(PayrollExportContext context);
}

public static class PayrollExportLayouts
{
    public const string Generic = "Generic";
    public const string AdpWorkforceNow = "AdpWorkforceNow";
    public const string ContractorPayments = "ContractorPayments";

    public static readonly IReadOnlyList<IPayrollExportLayout> All =
    [
        new GenericPayrollLayout(),
        new AdpWorkforceNowLayout(),
        new ContractorPaymentsLayout(),
    ];

    public static IPayrollExportLayout? Find(string? key) => All.FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));

    internal static string Name(DbEntity.Clinician clinician) => $"{clinician.LastName}, {clinician.FirstName}";

    internal static string Hours(int minutes) => CsvFormat.Number(minutes / 60m);

    internal static string Hours(decimal minutes) => CsvFormat.Number(minutes / 60m);
}
