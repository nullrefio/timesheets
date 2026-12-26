using Ganss.Xss;

namespace Nullref.Timesheets.Infrastructure;

/// <summary>
/// Strips markup from free text a user typed (shift notes, rejection reasons, expense
/// descriptions), standards.md §21. Links, images, scripts and buttons are removed outright.
/// </summary>
public static class HtmlUtilityExtensions
{
    public static string HtmlSanitize(this string text)
    {
        if (string.IsNullOrEmpty(text)) return text;

        var sanitizer = new HtmlSanitizer();
        sanitizer.AllowedAttributes.Remove("href");
        sanitizer.AllowedAttributes.Remove("src");
        sanitizer.AllowedTags.Remove("a");
        sanitizer.AllowedTags.Remove("code");
        sanitizer.AllowedTags.Remove("script");
        sanitizer.AllowedTags.Remove("button");
        sanitizer.AllowedTags.Remove("img");

        return sanitizer.Sanitize(text);
    }
}
