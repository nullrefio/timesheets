using System.Globalization;
using System.Text;

namespace Nullref.Timesheets.Infrastructure;

/// <summary>
/// Writes CSV that is safe to open in a spreadsheet. A text cell that begins with <c>=</c>, <c>+</c>, <c>-</c>, <c>@</c>,
/// a tab or a carriage return is treated as a formula by Excel and Sheets, so such cells get a leading apostrophe
/// (OWASP "CSV injection"). Numbers are never passed through the sanitizer, so negative amounts stay numeric.
/// </summary>
public static class CsvFormat
{
    private static readonly char[] FormulaStarts = ['=', '+', '-', '@', '\t', '\r'];

    /// <summary>Neutralises a free-text value that a spreadsheet would otherwise run as a formula.</summary>
    public static string SanitizeText(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        return value.IndexOfAny(FormulaStarts) == 0 ? "'" + value : value;
    }

    /// <summary>A text field: formula-sanitised, then quoted if it holds a comma, quote or line break.</summary>
    public static string Text(string? value) => Quote(SanitizeText(value));

    public static string Number(decimal value, int decimals = 2)
        => value.ToString("F" + decimals, CultureInfo.InvariantCulture);

    public static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    public static string Date(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Joins already-formatted fields into one CRLF-terminated record.</summary>
    public static string Row(params string[] fields) => string.Join(',', fields) + "\r\n";

    /// <summary>UTF-8 with a byte-order mark, which Excel needs to read non-ASCII names correctly.</summary>
    public static byte[] ToBytes(string csv) => new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray();

    public static string Quote(string value)
        => value.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
}
