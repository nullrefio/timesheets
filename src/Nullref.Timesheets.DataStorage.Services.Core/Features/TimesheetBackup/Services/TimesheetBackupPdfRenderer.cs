using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetBackup.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetBackup.Services;

/// <summary>Draws timesheet backups (shifts, expenses, signatures and approval trail) as one PDF, a section per timesheet. Internal: not an API operation.</summary>
public interface ITimesheetBackupPdfRenderer
{
    byte[] Render(string title, IReadOnlyList<TimesheetBackupData> sheets);
}

[ScopedLifetime]
public class TimesheetBackupPdfRenderer : ITimesheetBackupPdfRenderer
{
    private static readonly CultureInfo s_us = CultureInfo.GetCultureInfo("en-US");

    public TimesheetBackupPdfRenderer()
    {
        InvoiceFontResolver.Install();
    }

    public byte[] Render(string title, IReadOnlyList<TimesheetBackupData> sheets)
    {
        var document = new Document();
        document.Info.Title = title;
        document.Styles[StyleNames.Normal]!.Font.Name = InvoiceFontResolver.FamilyName;
        document.Styles[StyleNames.Normal]!.Font.Size = 9;

        foreach (var sheet in sheets)
        {
            var section = document.AddSection();
            section.PageSetup.PageFormat = PageFormat.Letter;
            section.PageSetup.LeftMargin = Unit.FromCentimeter(1.8);
            section.PageSetup.RightMargin = Unit.FromCentimeter(1.8);
            section.PageSetup.TopMargin = Unit.FromCentimeter(1.8);
            section.PageSetup.BottomMargin = Unit.FromCentimeter(1.8);
            Draw(section, sheet);
        }

        if (sheets.Count == 0)
            document.AddSection().AddParagraph("There are no timesheets to show.");

        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var stream = new MemoryStream();
        renderer.PdfDocument.Save(stream);
        return stream.ToArray();
    }

    private static void Draw(Section section, TimesheetBackupData sheet)
    {
        var head = section.AddParagraph("Timesheet backup");
        head.Format.Font.Size = 15;
        head.Format.Font.Bold = true;
        section.AddParagraph($"{sheet.Clinician} at {sheet.Facility}" + (string.IsNullOrWhiteSpace(sheet.AssignmentTitle) ? string.Empty : $" ({sheet.AssignmentTitle})"));
        section.AddParagraph($"Week of {sheet.WeekStart:yyyy-MM-dd} to {sheet.WeekEnd:yyyy-MM-dd}. Status: {sheet.Status}. Times are local to the facility ({sheet.TimeZoneId}).");
        Space(section);

        Heading(section, "Shifts");
        if (sheet.Shifts.Count == 0)
            section.AddParagraph("No shifts.");
        else
        {
            var table = Table(section, 3.0, 2.8, 2.8, 2.0, 2.0, 3.0, 1.8);
            Row(table, true, "Date", "Start", "End", "Break", "Paid", "Type", "Unit");
            foreach (var s in sheet.Shifts)
                Row(table, false, $"{s.Start.Date:ddd yyyy-MM-dd}", $"{s.Start:HH:mm}", $"{s.End:HH:mm}", $"{s.UnpaidBreakMinutes} min", Hours(s.PaidMinutes), s.Type, s.Unit ?? string.Empty);
            var total = table.AddRow();
            total.Format.Font.Bold = true;
            total.Cells[0].MergeRight = 3;
            total.Cells[0].AddParagraph("Total paid hours").Format.Alignment = ParagraphAlignment.Right;
            total.Cells[4].AddParagraph(Hours(sheet.PaidMinutes));
        }

        Space(section);
        Heading(section, "Expenses");
        if (sheet.Expenses.Count == 0)
            section.AddParagraph("No expenses.");
        else
        {
            var table = Table(section, 2.6, 2.4, 6.4, 2.2, 1.8, 2.0);
            Row(table, true, "Date", "Type", "Description", "Amount", "Receipts", "Billed");
            foreach (var e in sheet.Expenses)
                Row(table, false, $"{e.Date:yyyy-MM-dd}", e.Type, e.Detail is null ? e.Description : $"{e.Description} ({e.Detail})", Money(e.Amount), e.Receipts.ToString(s_us), e.Billable ? "Yes" : "No");
        }

        Space(section);
        Heading(section, "Signatures");
        if (sheet.Signatures.Count == 0)
            section.AddParagraph("No signatures were recorded for this timesheet.");
        foreach (var sign in sheet.Signatures)
        {
            var line = section.AddParagraph($"{sign.SignerName} ({sign.Role}{(sign.ViaApprovalLink ? ", by emailed link" : string.Empty)}) on {sign.AttestedUtc:yyyy-MM-dd HH:mm} UTC");
            line.Format.Font.Bold = true;
            section.AddParagraph($"\"{sign.StatementText}\"" + (sign.WasTyped ? " Signed by typing their name." : " Recorded under the account name."));
        }

        Space(section);
        Heading(section, "Approval trail");
        if (sheet.Events.Count == 0)
            section.AddParagraph("No history yet.");
        else
        {
            var table = Table(section, 3.6, 4.0, 3.8, 6.0);
            Row(table, true, "When (UTC)", "What", "Who", "Reason");
            foreach (var e in sheet.Events)
                Row(table, false, $"{e.OccurredUtc:yyyy-MM-dd HH:mm}", e.What, e.Actor, e.Reason ?? string.Empty);
        }
    }

    private static void Heading(Section section, string text)
    {
        var p = section.AddParagraph(text);
        p.Format.Font.Size = 11;
        p.Format.Font.Bold = true;
        p.Format.SpaceAfter = Unit.FromCentimeter(0.15);
    }

    private static void Space(Section section) => section.AddParagraph().Format.SpaceAfter = Unit.FromCentimeter(0.3);

    private static Table Table(Section section, params double[] widthsCm)
    {
        var table = section.AddTable();
        table.Borders.Width = 0.25;
        table.Borders.Color = Colors.Gray;
        foreach (var w in widthsCm)
            table.AddColumn(Unit.FromCentimeter(w));
        return table;
    }

    private static void Row(Table table, bool header, params string[] cells)
    {
        var row = table.AddRow();
        if (header)
        {
            row.HeadingFormat = true;
            row.Format.Font.Bold = true;
            row.Shading.Color = Colors.LightGray;
        }

        for (var i = 0; i < cells.Length; i++)
            row.Cells[i].AddParagraph(cells[i]);
    }

    private static string Hours(int minutes) => (minutes / 60m).ToString("0.00", s_us) + " h";

    private static string Money(decimal amount) => amount < 0 ? "-" + (-amount).ToString("N2", s_us) : amount.ToString("N2", s_us);
}
