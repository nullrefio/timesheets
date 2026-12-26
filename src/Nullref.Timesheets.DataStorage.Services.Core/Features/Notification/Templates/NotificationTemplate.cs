using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Templates;

/// <summary>The values a template fills its <c>{{tokens}}</c> from. Keys are case-sensitive.</summary>
public sealed class NotificationData : Dictionary<string, string>
{
    public NotificationData()
        : base(StringComparer.Ordinal)
    {
    }

    public NotificationData With(string key, string? value)
    {
        this[key] = value ?? string.Empty;
        return this;
    }
}

/// <summary>An email subject, HTML body, plain-text alternative and (when the kind has one) the text message.</summary>
public sealed record RenderedNotification(string Subject, string Html, string Text, string? Sms);

/// <summary>The words of a message with the values filled in, without the page around it: what the public site shows.</summary>
public sealed record NotificationPreview(string Subject, string Preheader, IReadOnlyList<string> Paragraphs, string? ButtonLabel, string? Sms);

/// <summary>
/// One kind of message: the words, and nothing about how it is sent. Paragraphs, subject and text message use <c>{{token}}</c> markers.
/// A token that has no value is an error (it would otherwise reach a person as the literal marker); only the button's link may be absent,
/// in which case the button is left out.
/// </summary>
public sealed record NotificationTemplate(
    NotificationKindConstants Kind,
    string Subject,
    string Preheader,
    string[] Paragraphs,
    string? ButtonLabel,
    string? ButtonUrlToken,
    string? SmsText)
{
    /// <summary>The longest text message a single segment holds.</summary>
    public const int SmsLimit = 160;

    private static readonly Regex s_token = new(@"\{\{(?<name>[A-Za-z][A-Za-z0-9]*)\}\}", RegexOptions.Compiled);

    public RenderedNotification Render(NotificationData data, InvoiceSettings agency)
    {
        var subject = Fill(Subject, data, encode: false);
        var paragraphsText = Paragraphs.Select(x => Fill(x, data, encode: false)).ToList();
        var paragraphsHtml = Paragraphs.Select(x => Fill(x, data, encode: true)).ToList();

        string? buttonUrl = null;
        if (ButtonUrlToken is not null && data.TryGetValue(ButtonUrlToken, out var url) && !string.IsNullOrWhiteSpace(url))
            buttonUrl = url;

        var text = new StringBuilder();
        foreach (var paragraph in paragraphsText)
            text.Append(paragraph).Append("\n\n");

        if (buttonUrl is not null && ButtonLabel is not null)
            text.Append(ButtonLabel).Append(": ").Append(buttonUrl).Append("\n\n");

        text.Append("-- \n").Append(agency.AgencyName);
        foreach (var line in agency.AgencyAddressLines)
            text.Append('\n').Append(line);

        var html = EmailLayout.Render(
            subject,
            Fill(Preheader, data, encode: false),
            paragraphsHtml,
            buttonUrl is not null ? ButtonLabel : null,
            buttonUrl,
            agency);

        return new RenderedNotification(subject, html, text.ToString(), SmsText is null ? null : FitSms(SmsText, data));
    }

    /// <summary>The same words <see cref="Render"/> uses, as plain text parts.</summary>
    public NotificationPreview Preview(NotificationData data)
        => new(
            Fill(Subject, data, encode: false),
            Fill(Preheader, data, encode: false),
            Paragraphs.Select(x => Fill(x, data, encode: false)).ToList(),
            ButtonUrlToken is not null && data.TryGetValue(ButtonUrlToken, out var url) && !string.IsNullOrWhiteSpace(url) ? ButtonLabel : null,
            SmsText is null ? null : FitSms(SmsText, data));

    /// <summary>Fills the markers; with <paramref name="encode"/> the values are HTML-encoded, so a name or a reason can never inject markup.</summary>
    public static string Fill(string template, NotificationData data, bool encode)
        => s_token.Replace(template, match =>
        {
            var name = match.Groups["name"].Value;
            if (!data.TryGetValue(name, out var value))
                throw new KeyNotFoundException($"The notification template needs a value for '{name}'.");

            return encode ? WebUtility.HtmlEncode(value) : value;
        });

    /// <summary>
    /// A text message of at most <see cref="SmsLimit"/> characters. The final token (the link) is kept whole; the words before it give way,
    /// ending in an ellipsis, so the link never gets cut.
    /// </summary>
    private static string FitSms(string template, NotificationData data)
    {
        var filled = Fill(template, data, encode: false).Trim();
        if (filled.Length <= SmsLimit)
            return filled;

        var lastToken = s_token.Matches(template).LastOrDefault();
        if (lastToken is { } match && match.Index + match.Length == template.Length)
        {
            var link = data[match.Groups["name"].Value];
            var head = Fill(template[..match.Index], data, encode: false).TrimEnd();
            var room = SmsLimit - link.Length - 2; // the ellipsis and the space before the link
            if (room > 10)
                return head[..Math.Min(head.Length, room)].TrimEnd() + "… " + link;
        }

        return filled[..(SmsLimit - 1)] + "…";
    }
}
