using System.Text.RegularExpressions;

namespace Nullref.Timesheets.Infrastructure;

/// <summary>Turns what a person types into E.164, for sending a text.</summary>
/// <remarks>
/// Ten digits (or eleven starting with 1) are US numbers. Anything else must already start with <c>+</c> and carry 8 to 15 digits.
/// </remarks>
public static partial class PhoneNumber
{
    /// <summary>The E.164 form, or null when the text is not a usable number.</summary>
    public static string? TryNormalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var trimmed = text.Trim();
        var digits = NonDigits().Replace(trimmed, string.Empty);

        if (trimmed.StartsWith('+'))
            return digits.Length is >= 8 and <= 15 && digits[0] != '0' ? "+" + digits : null;

        if (digits.Length == 11 && digits[0] == '1')
            digits = digits[1..];

        // North American numbers never start an area code or exchange with 0 or 1.
        if (digits.Length == 10 && digits[0] is >= '2' and <= '9' && digits[3] is >= '2' and <= '9')
            return "+1" + digits;

        return null;
    }

    /// <summary>A readable form for screens: <c>(202) 555-0143</c> for a US number, otherwise unchanged.</summary>
    public static string Display(string? e164)
    {
        if (e164 is { Length: 12 } && e164.StartsWith("+1", StringComparison.Ordinal))
            return $"({e164.Substring(2, 3)}) {e164.Substring(5, 3)}-{e164.Substring(8, 4)}";

        return e164 ?? string.Empty;
    }

    [GeneratedRegex(@"\D")]
    private static partial Regex NonDigits();
}
