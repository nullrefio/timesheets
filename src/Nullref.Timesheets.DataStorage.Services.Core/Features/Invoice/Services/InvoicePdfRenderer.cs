using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;
using PdfSharp.Fonts;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;

/// <summary>Draws an invoice as a PDF. Internal: not an API operation (the download goes through <c>InvoiceService.GetPdf</c>).</summary>
public interface IInvoicePdfRenderer
{
    byte[] Render(InvoiceModel invoice, FacilityModel facility);
}

/// <summary>
/// Renders with PDFsharp and MigraDoc (the library chosen in step 1: pure managed code, no licence key,
/// no native dependency).
/// </summary>
/// <remarks>
/// PDFsharp does not read system fonts on Linux, so <see cref="InvoiceFontResolver"/> looks for a regular and a
/// bold TrueType face in the usual Windows and Linux locations (Arial, Liberation Sans, DejaVu Sans) and fails
/// with a clear message if none is installed. A container image must therefore include one of those fonts.
/// </remarks>
[ScopedLifetime]
public class InvoicePdfRenderer : IInvoicePdfRenderer
{
    private static readonly CultureInfo s_us = CultureInfo.GetCultureInfo("en-US");
    private readonly InvoiceSettings _settings;

    public InvoicePdfRenderer(InvoiceSettings settings)
    {
        _settings = settings.ThrowIfArgumentNull();
        InvoiceFontResolver.Install();
    }

    public byte[] Render(InvoiceModel invoice, FacilityModel facility)
    {
        var document = new Document();
        document.Info.Title = invoice.InvoiceNumber ?? "Draft invoice";
        document.Styles[StyleNames.Normal]!.Font.Name = InvoiceFontResolver.FamilyName;
        document.Styles[StyleNames.Normal]!.Font.Size = 9;

        var section = document.AddSection();
        section.PageSetup.PageFormat = PageFormat.Letter;
        section.PageSetup.LeftMargin = Unit.FromCentimeter(1.8);
        section.PageSetup.RightMargin = Unit.FromCentimeter(1.8);
        section.PageSetup.TopMargin = Unit.FromCentimeter(1.8);
        section.PageSetup.BottomMargin = Unit.FromCentimeter(1.8);

        Header(section, invoice);
        Parties(section, invoice, facility);
        Lines(section, invoice);
        Footer(section, invoice);

        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var stream = new MemoryStream();
        renderer.PdfDocument.Save(stream);
        return stream.ToArray();
    }

    private void Header(Section section, InvoiceModel invoice)
    {
        var table = section.AddTable();
        table.AddColumn(Unit.FromCentimeter(10));
        table.AddColumn(Unit.FromCentimeter(7.4));
        var row = table.AddRow();

        var left = row.Cells[0].AddParagraph(_settings.AgencyName);
        left.Format.Font.Size = 14;
        left.Format.Font.Bold = true;
        foreach (var line in _settings.AgencyAddressLines)
            row.Cells[0].AddParagraph(line);

        var title = row.Cells[1].AddParagraph(invoice.Status == InvoiceStatusConstants.Draft ? "DRAFT INVOICE" : "INVOICE");
        title.Format.Alignment = ParagraphAlignment.Right;
        title.Format.Font.Size = 16;
        title.Format.Font.Bold = true;

        if (invoice.InvoiceNumber is not null)
            Right(row.Cells[1], $"No. {invoice.InvoiceNumber}", bold: true);
        if (invoice.Status == InvoiceStatusConstants.Void)
            Right(row.Cells[1], "VOID", bold: true);
        if (invoice.Status == InvoiceStatusConstants.Paid)
            Right(row.Cells[1], "PAID", bold: true);

        section.AddParagraph().Format.SpaceAfter = Unit.FromCentimeter(0.4);
    }

    private static void Parties(Section section, InvoiceModel invoice, FacilityModel facility)
    {
        var table = section.AddTable();
        table.AddColumn(Unit.FromCentimeter(10));
        table.AddColumn(Unit.FromCentimeter(7.4));
        var row = table.AddRow();

        var bill = row.Cells[0].AddParagraph("Bill to");
        bill.Format.Font.Bold = true;
        row.Cells[0].AddParagraph(facility.Name);
        if (!string.IsNullOrWhiteSpace(facility.AddressLine1)) row.Cells[0].AddParagraph(facility.AddressLine1);
        var cityLine = string.Join(", ", new[] { facility.City, string.Join(' ', new[] { facility.State, facility.PostalCode }.Where(x => !string.IsNullOrWhiteSpace(x))) }.Where(x => !string.IsNullOrWhiteSpace(x)));
        if (cityLine.Length > 0) row.Cells[0].AddParagraph(cityLine);
        if (!string.IsNullOrWhiteSpace(facility.BillingContactName)) row.Cells[0].AddParagraph($"Attn: {facility.BillingContactName}");

        Right(row.Cells[1], $"Period: {invoice.PeriodStart:yyyy-MM-dd} to {invoice.PeriodEnd:yyyy-MM-dd}");
        if (invoice.IssuedUtc is not null) Right(row.Cells[1], $"Issued: {invoice.IssuedUtc.Value.Date:yyyy-MM-dd}");
        if (invoice.DueDate is not null) Right(row.Cells[1], $"Due: {invoice.DueDate.Value:yyyy-MM-dd}");

        section.AddParagraph().Format.SpaceAfter = Unit.FromCentimeter(0.4);
    }

    private static void Lines(Section section, InvoiceModel invoice)
    {
        var table = section.AddTable();
        table.Borders.Width = 0.25;
        table.Borders.Color = Colors.Gray;
        table.Rows.LeftIndent = 0;
        table.AddColumn(Unit.FromCentimeter(9.2));
        table.AddColumn(Unit.FromCentimeter(2.4));
        table.AddColumn(Unit.FromCentimeter(2.8));
        table.AddColumn(Unit.FromCentimeter(3.0));

        var head = table.AddRow();
        head.HeadingFormat = true;
        head.Format.Font.Bold = true;
        head.Shading.Color = Colors.LightGray;
        Cell(head, 0, "Description", ParagraphAlignment.Left);
        Cell(head, 1, "Hours / units", ParagraphAlignment.Right);
        Cell(head, 2, "Rate", ParagraphAlignment.Right);
        Cell(head, 3, "Amount", ParagraphAlignment.Right);

        foreach (var line in invoice.Lines.OrderBy(x => x.SortOrder))
        {
            var row = table.AddRow();
            Cell(row, 0, line.Description, ParagraphAlignment.Left);
            Cell(row, 1, Quantity(line), ParagraphAlignment.Right);
            Cell(row, 2, line.BillRate == 0 ? string.Empty : Money(line.BillRate), ParagraphAlignment.Right);
            Cell(row, 3, Money(line.Amount), ParagraphAlignment.Right);
        }

        var total = table.AddRow();
        total.Format.Font.Bold = true;
        total.Cells[0].MergeRight = 2;
        Cell(total, 0, "Total (USD)", ParagraphAlignment.Right);
        Cell(total, 3, Money(invoice.Total), ParagraphAlignment.Right);
    }

    private void Footer(Section section, InvoiceModel invoice)
    {
        section.AddParagraph().Format.SpaceAfter = Unit.FromCentimeter(0.4);

        if (!string.IsNullOrWhiteSpace(invoice.Notes))
            section.AddParagraph(invoice.Notes);

        if (invoice.Status == InvoiceStatusConstants.Void)
        {
            var voided = section.AddParagraph($"This invoice was voided. Reason: {invoice.VoidReason}");
            voided.Format.Font.Bold = true;
        }

        if (invoice.PaidAmount > 0 && invoice.Status is InvoiceStatusConstants.Issued or InvoiceStatusConstants.Paid)
        {
            var paid = section.AddParagraph($"Paid to date: {Money(invoice.PaidAmount)}. Amount due: {Money(invoice.AmountDue)}.");
            paid.Format.Font.Bold = true;
        }

        if (invoice.Status is InvoiceStatusConstants.Issued or InvoiceStatusConstants.Paid)
            section.AddParagraph(_settings.RemitTo);

        if (invoice.Status == InvoiceStatusConstants.Issued && !string.IsNullOrWhiteSpace(invoice.PaymentUrl))
        {
            var pay = section.AddParagraph("Pay online by card or bank transfer: ");
            pay.Format.SpaceBefore = Unit.FromCentimeter(0.2);
            pay.AddHyperlink(invoice.PaymentUrl, HyperlinkType.Url).AddText(invoice.PaymentUrl);
        }
    }

    private static void Cell(Row row, int index, string text, ParagraphAlignment alignment)
    {
        var paragraph = row.Cells[index].AddParagraph(text);
        paragraph.Format.Alignment = alignment;
    }

    private static void Right(Cell cell, string text, bool bold = false)
    {
        var paragraph = cell.AddParagraph(text);
        paragraph.Format.Alignment = ParagraphAlignment.Right;
        paragraph.Format.Font.Bold = bold;
    }

    private static string Quantity(InvoiceLineModel line)
    {
        if (line.Kind == InvoiceLineKindConstants.Expense) return string.Empty;
        if (line.Minutes != 0) return (line.Minutes / 60m).ToString("0.00", s_us) + " h";
        if (line.Units != 0) return line.Units.ToString("0.##", s_us);
        return string.Empty;
    }

    private static string Money(decimal amount)
        => amount < 0 ? "-" + (-amount).ToString("N2", s_us) : amount.ToString("N2", s_us);
}

/// <summary>
/// Finds a regular and a bold TrueType face on the machine, because PDFsharp reads no system fonts on Linux.
/// </summary>
public sealed class InvoiceFontResolver : IFontResolver
{
    public const string FamilyName = "InvoiceSans";

    private static readonly object s_lock = new();
    private static bool s_installed;

    private static readonly string[][] s_candidates =
    [
        // [regular, bold]
        [@"C:\Windows\Fonts\arial.ttf", @"C:\Windows\Fonts\arialbd.ttf"],
        ["/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf", "/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf"],
        ["/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"],
        ["/usr/share/fonts/dejavu/DejaVuSans.ttf", "/usr/share/fonts/dejavu/DejaVuSans-Bold.ttf"],
        ["/Library/Fonts/Arial.ttf", "/Library/Fonts/Arial Bold.ttf"],
    ];

    private readonly string _regular;
    private readonly string _bold;

    private InvoiceFontResolver(string regular, string bold)
    {
        _regular = regular;
        _bold = bold;
    }

    public static void Install()
    {
        lock (s_lock)
        {
            if (s_installed)
                return;

            var pair = s_candidates.FirstOrDefault(x => File.Exists(x[0]) && File.Exists(x[1]))
                ?? throw new InvalidOperationException(
                    "No usable font for invoice PDFs. Install Liberation Sans or DejaVu Sans (fonts-liberation / fonts-dejavu-core) on this machine.");

            GlobalFontSettings.FontResolver = new InvoiceFontResolver(pair[0], pair[1]);
            s_installed = true;
        }
    }

    public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic)
        => new(isBold ? "bold" : "regular");

    public byte[]? GetFont(string faceName)
        => File.ReadAllBytes(faceName == "bold" ? _bold : _regular);
}
