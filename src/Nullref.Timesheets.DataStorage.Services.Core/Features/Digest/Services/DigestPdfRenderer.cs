using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Digest.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Digest.Services;

/// <summary>Draws the weekly digest as one letter-size page with the same renderer and font as invoices. Internal: not an API operation.</summary>
public interface IDigestPdfRenderer
{
    byte[] Render(DigestModel digest, string agencyName);
}

[ScopedLifetime]
public class DigestPdfRenderer : IDigestPdfRenderer
{
    public DigestPdfRenderer()
    {
        InvoiceFontResolver.Install();
    }

    public byte[] Render(DigestModel digest, string agencyName)
    {
        var document = new Document();
        document.Info.Title = $"Weekly digest, {digest.WeekLabel}";
        document.Styles[StyleNames.Normal]!.Font.Name = InvoiceFontResolver.FamilyName;
        document.Styles[StyleNames.Normal]!.Font.Size = 9;

        var section = document.AddSection();
        section.PageSetup.PageFormat = PageFormat.Letter;
        section.PageSetup.LeftMargin = Unit.FromCentimeter(1.6);
        section.PageSetup.RightMargin = Unit.FromCentimeter(1.6);
        section.PageSetup.TopMargin = Unit.FromCentimeter(1.4);
        section.PageSetup.BottomMargin = Unit.FromCentimeter(1.4);

        var head = section.AddParagraph($"{agencyName}: your week at a glance");
        head.Format.Font.Size = 15;
        head.Format.Font.Bold = true;
        section.AddParagraph($"Week of {digest.WeekLabel}. Figures are gross, from approved timesheets; unapproved time is estimated at the regular rate.");

        Lines(section, "Key figures", digest.Kpis, 6.5, 11.3);
        Lines(section, "Revenue at risk", digest.RevenueAtRisk, 9.0, 8.8);
        Lines(section, "Cash forecast", digest.CashForecast, 9.0, 8.8);
        Margins(section, $"Best five facilities by margin ({digest.MarginPeriodLabel})", digest.TopMargin);
        Margins(section, $"Weakest five facilities by margin ({digest.MarginPeriodLabel})", digest.BottomMargin);
        Lines(section, "Credentials expiring", digest.Credentials, 11.0, 6.8);

        var foot = section.AddParagraph($"Open the overview: {digest.OverviewUrl}");
        foot.Format.SpaceBefore = Unit.FromCentimeter(0.4);
        foot.Format.Font.Size = 8;
        foot.Format.Font.Color = Colors.Gray;
        var note = section.AddParagraph("Demonstration data only; amounts are gross.");
        note.Format.Font.Size = 8;
        note.Format.Font.Color = Colors.Gray;

        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var stream = new MemoryStream();
        renderer.PdfDocument.Save(stream);
        return stream.ToArray();
    }

    private static void Lines(Section section, string title, List<DigestLineModel> lines, double labelCm, double valueCm)
    {
        if (lines.Count == 0)
            return;

        Heading(section, title);
        var table = NewTable(section, labelCm, valueCm);
        foreach (var line in lines)
        {
            var row = table.AddRow();
            row.Cells[0].AddParagraph(line.Label);
            row.Cells[1].AddParagraph(line.Value).Format.Font.Bold = true;
        }
    }

    private static void Margins(Section section, string title, List<DigestMarginModel> rows)
    {
        if (rows.Count == 0)
            return;

        Heading(section, title);
        var table = NewTable(section, 8.0, 3.4, 3.4, 2.8);
        var head = table.AddRow();
        head.Shading.Color = Colors.LightGray;
        head.Format.Font.Bold = true;
        head.Cells[0].AddParagraph("Facility");
        head.Cells[1].AddParagraph("Billed").Format.Alignment = ParagraphAlignment.Right;
        head.Cells[2].AddParagraph("Margin").Format.Alignment = ParagraphAlignment.Right;
        head.Cells[3].AddParagraph("Margin %").Format.Alignment = ParagraphAlignment.Right;
        foreach (var row in rows)
        {
            var r = table.AddRow();
            r.Cells[0].AddParagraph(row.Name);
            r.Cells[1].AddParagraph(row.Billed).Format.Alignment = ParagraphAlignment.Right;
            r.Cells[2].AddParagraph(row.Margin).Format.Alignment = ParagraphAlignment.Right;
            r.Cells[3].AddParagraph(row.MarginPercent).Format.Alignment = ParagraphAlignment.Right;
        }
    }

    private static void Heading(Section section, string text)
    {
        var p = section.AddParagraph(text);
        p.Format.Font.Size = 11;
        p.Format.Font.Bold = true;
        p.Format.SpaceBefore = Unit.FromCentimeter(0.35);
        p.Format.SpaceAfter = Unit.FromCentimeter(0.12);
    }

    private static Table NewTable(Section section, params double[] widthsCm)
    {
        var table = section.AddTable();
        table.Borders.Width = 0.25;
        table.Borders.Color = Colors.Gray;
        foreach (var w in widthsCm)
            table.AddColumn(Unit.FromCentimeter(w));
        return table;
    }
}
