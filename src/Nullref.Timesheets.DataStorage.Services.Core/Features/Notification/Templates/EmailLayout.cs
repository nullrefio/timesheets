using System.Net;
using System.Text;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Templates;

/// <summary>
/// The one branded email layout every message shares: wordmark header, the paragraphs, a bulletproof button and a footer with the agency's
/// name and address. Table-based with inline styles, because mail clients ignore most of modern CSS; a small style block gives dark-mode clients a
/// dark palette. Every value is encoded by the caller (<see cref="NotificationTemplate.Fill"/> with encoding) or here.
/// </summary>
public static class EmailLayout
{
    public const string Primary = "#1f5fbf";

    public static string Render(string title, string preheader, IReadOnlyList<string> paragraphsHtml, string? buttonLabel, string? buttonUrl, InvoiceSettings agency)
    {
        var html = new StringBuilder();
        html.Append("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\">")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">")
            .Append("<meta name=\"color-scheme\" content=\"light dark\"><meta name=\"supported-color-schemes\" content=\"light dark\">")
            .Append("<title>").Append(WebUtility.HtmlEncode(title)).Append("</title>")
            .Append("<style>")
            .Append("@media (prefers-color-scheme: dark){.page{background:#11151c!important}.card{background:#1a2029!important;border-color:#394354!important}")
            .Append(".ink{color:#e8ecf3!important}.muted{color:#aab3c2!important}.btn{background:#6aa4ff!important;color:#0b1220!important}}")
            .Append("@media (max-width:480px){.card{padding:20px!important}}")
            .Append("</style></head>")
            .Append("<body style=\"margin:0;padding:0;background:#f6f7f9;\">");

        // Hidden preheader: the line mail clients show beside the subject.
        html.Append("<div style=\"display:none;max-height:0;overflow:hidden;opacity:0;color:transparent;\">")
            .Append(WebUtility.HtmlEncode(preheader)).Append("</div>");

        html.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" class=\"page\" style=\"background:#f6f7f9;\"><tr><td align=\"center\" style=\"padding:24px 12px;\">")
            .Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"max-width:600px;\">");

        html.Append("<tr><td style=\"padding:0 4px 14px 4px;font-family:Segoe UI,Roboto,Helvetica,Arial,sans-serif;font-size:18px;font-weight:700;color:")
            .Append(Primary).Append(";\">")
            .Append("<span style=\"display:inline-block;width:14px;height:14px;border-radius:7px;background:").Append(Primary).Append(";margin-right:8px;vertical-align:-1px;\"></span>Timesheets</td></tr>");

        html.Append("<tr><td class=\"card\" style=\"background:#ffffff;border:1px solid #cfd5df;border-radius:10px;padding:28px;font-family:Segoe UI,Roboto,Helvetica,Arial,sans-serif;\">");
        html.Append("<h1 class=\"ink\" style=\"margin:0 0 16px 0;font-size:20px;line-height:1.3;color:#1a2230;\">").Append(WebUtility.HtmlEncode(title)).Append("</h1>");
        foreach (var paragraph in paragraphsHtml)
            html.Append("<p class=\"ink\" style=\"margin:0 0 14px 0;font-size:15px;line-height:1.55;color:#1a2230;\">").Append(paragraph).Append("</p>");

        if (buttonLabel is not null && buttonUrl is not null)
        {
            html.Append("<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:20px 0 6px 0;\"><tr><td>")
                .Append("<a class=\"btn\" href=\"").Append(WebUtility.HtmlEncode(buttonUrl)).Append("\" target=\"_blank\" rel=\"noopener\" style=\"display:inline-block;background:")
                .Append(Primary).Append(";color:#ffffff;text-decoration:none;font-weight:600;font-size:15px;padding:12px 22px;border-radius:8px;\">")
                .Append(WebUtility.HtmlEncode(buttonLabel)).Append("</a></td></tr></table>");
        }

        html.Append("</td></tr>");

        html.Append("<tr><td class=\"muted\" style=\"padding:16px 6px 0 6px;font-family:Segoe UI,Roboto,Helvetica,Arial,sans-serif;font-size:12px;line-height:1.5;color:#505b6e;\">")
            .Append("<b>").Append(WebUtility.HtmlEncode(agency.AgencyName)).Append("</b>");
        foreach (var line in agency.AgencyAddressLines)
            html.Append("<br>").Append(WebUtility.HtmlEncode(line));
        html.Append("</td></tr></table></td></tr></table></body></html>");

        return html.ToString();
    }
}
