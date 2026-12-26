using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Services;

/// <param name="Content">The scan's bytes (a PDF, JPEG or PNG).</param>
/// <param name="ContentType">The scan's type, as sniffed from the bytes.</param>
/// <param name="WeekStart">First day of the timesheet's week.</param>
/// <param name="WeekEnd">Last day of the timesheet's week.</param>
public sealed record DocumentExtractionRequest(byte[] Content, string ContentType, LocalDate WeekStart, LocalDate WeekEnd);

/// <summary>
/// Reads a photographed or scanned paper timesheet. It returns the reader's raw JSON answer, in the shape of
/// <see cref="Utilities.DocumentExtraction.SchemaJson"/>; the service validates it, so an implementation never has to be trusted.
/// No registered implementation means scans are stored without being read.
/// </summary>
public interface IDocumentExtractor
{
    Task<string> Extract(DocumentExtractionRequest request, CancellationToken cancellationToken);
}
