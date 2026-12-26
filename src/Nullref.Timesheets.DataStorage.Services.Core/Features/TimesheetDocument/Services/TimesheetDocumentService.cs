using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Services;

public interface ITimesheetDocumentService
{
    [QueryMethod]
    Task<List<TimesheetDocumentModel>> List(Guid timesheetId);
    [QueryMethod]
    Task<TimesheetDocumentContentModel> GetContent(Guid timesheetId, Guid documentId);
    [CommandMethod]
    Task<TimesheetDocumentModel> Add(Guid timesheetId, AddTimesheetDocumentModel model);
    [CommandMethod]
    Task Delete(Guid timesheetId, Guid documentId);
}

/// <summary>
/// The facility's paper timesheet, photographed or scanned, kept with the week as backup.
/// </summary>
/// <remarks>
/// A scan is a PDF, JPEG, PNG or HEIC up to 10 MB (the file's own bytes decide the type), at most ten per timesheet, added while the week is still
/// editable. It is always stored. When a reader (<see cref="IDocumentExtractor"/>) is configured the scan is also read, and the answer is checked against
/// the schema and the week: a malformed answer, or any failure of the reader, leaves the scan stored with status Failed and the clinician typing the
/// hours beside it. A good answer is kept as suggestions only. Reading a scan never creates or changes a shift.
/// </remarks>
[ScopedLifetime]
public class TimesheetDocumentService : ServiceBase, ITimesheetDocumentService
{
    public const int MaxDocumentsPerTimesheet = 10;

    public const string NotReadMessage = "The scan is stored with the timesheet. Type the hours beside it.";

    private readonly IReadOnlyList<IDocumentExtractor> _extractors;

    public TimesheetDocumentService(IServiceConfiguration serviceConfiguration, IEnumerable<IDocumentExtractor> extractors)
        : base(serviceConfiguration)
    {
        _extractors = extractors.ThrowIfArgumentNull().ToList();
    }

    public async Task<List<TimesheetDocumentModel>> List(Guid timesheetId)
    {
        var timesheet = await (await VisibleTimesheets()).Where(x => x.Id == timesheetId).Select(x => new { x.WeekStart }).FirstOrDefaultAsync()
            .ThrowIfNotFoundAsync(nameof(_context.Timesheet));

        var rows = await _context.TimesheetDocument.AsNoTracking()
            .Where(x => x.TimesheetId == timesheetId)
            .OrderBy(x => x.FileName).ThenBy(x => x.Id)
            .Select(x => new
            {
                x.Id, x.FileName, x.ContentType, x.SizeBytes, x.ExtractionStatus, x.ExtractionMessage, x.ExtractionJson,
            })
            .ToListAsync();

        var weekStart = LocalDate.FromDateOnly(timesheet.WeekStart);
        return rows.Select(x => ToModel(x.Id, x.FileName, x.ContentType, x.SizeBytes, x.ExtractionStatus, x.ExtractionMessage, x.ExtractionJson, weekStart)).ToList();
    }

    public async Task<TimesheetDocumentContentModel> GetContent(Guid timesheetId, Guid documentId)
    {
        if (!await (await VisibleTimesheets()).AnyAsync(x => x.Id == timesheetId))
            throw new EntityNotFoundException(nameof(_context.Timesheet));

        var document = await _context.TimesheetDocument.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == documentId && x.TimesheetId == timesheetId)
            .ThrowIfNotFoundAsync(nameof(_context.TimesheetDocument));

        return new TimesheetDocumentContentModel { FileName = document.FileName, ContentType = document.ContentType, Content = document.Content };
    }

    public async Task<TimesheetDocumentModel> Add(Guid timesheetId, AddTimesheetDocumentModel model)
    {
        model.Validate();
        var caller = await RequirePermission(PermissionConstants.TimesheetRecord);

        var timesheet = await OwnEditableTimesheet(timesheetId);

        var count = await _context.TimesheetDocument.CountAsync(x => x.TimesheetId == timesheetId);
        if (count >= MaxDocumentsPerTimesheet)
            throw new RequestValidationException(nameof(model.Content), $"A timesheet has at most {MaxDocumentsPerTimesheet} scans.");

        var type = DocumentFiles.Sniff(model.Content)
            ?? throw new RequestValidationException(nameof(model.Content), "A scan must be a PDF, JPG, PNG or HEIC file.");
        if (!DocumentFiles.Matches(type, model.ContentType))
            throw new RequestValidationException(nameof(model.ContentType), "The file is not of the type it was declared as.");

        var entity = new DbEntity.TimesheetDocument
        {
            TimesheetId = timesheetId,
            FileName = ReceiptFiles.SafeFileName(model.FileName),
            ContentType = type,
            SizeBytes = model.Content.Length,
            Content = model.Content,
            UploadedByUserId = caller.Id,
        };

        var weekStart = LocalDate.FromDateOnly(timesheet.WeekStart);
        await Read(entity, weekStart, FacilityCalendar.WeekEndOf(weekStart));

        _context.TimesheetDocument.Add(entity);
        await _context.SaveChangesAsync();

        return ToModel(entity.Id, entity.FileName, entity.ContentType, entity.SizeBytes, entity.ExtractionStatus, entity.ExtractionMessage, entity.ExtractionJson, weekStart);
    }

    public async Task Delete(Guid timesheetId, Guid documentId)
    {
        await RequirePermission(PermissionConstants.TimesheetRecord);
        await OwnEditableTimesheet(timesheetId);

        var document = await _context.TimesheetDocument
            .FirstOrDefaultAsync(x => x.Id == documentId && x.TimesheetId == timesheetId)
            .ThrowIfNotFoundAsync(nameof(_context.TimesheetDocument));

        _context.TimesheetDocument.Remove(document);
        await _context.SaveChangesAsync();
    }

    /// <summary>Sets the extraction status of a new document. Never throws for a reader problem.</summary>
    private async Task Read(DbEntity.TimesheetDocument entity, LocalDate weekStart, LocalDate weekEnd)
    {
        var extractor = _extractors.FirstOrDefault();
        if (extractor is null)
        {
            entity.ExtractionStatus = DocumentExtractionStatusConstants.NotAttempted;
            entity.ExtractionMessage = NotReadMessage;
            return;
        }

        if (!DocumentFiles.CanBeRead(entity.ContentType, entity.SizeBytes))
        {
            entity.ExtractionStatus = DocumentExtractionStatusConstants.Unsupported;
            entity.ExtractionMessage = entity.ContentType == DocumentFiles.Heic
                ? "A HEIC photo is stored but cannot be read automatically. Type the hours beside it, or upload a JPG or PDF."
                : "A photo over 5 MB is stored but cannot be read automatically. Type the hours beside it, or upload a smaller photo.";
            return;
        }

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
            var json = await extractor.Extract(new DocumentExtractionRequest(entity.Content, entity.ContentType, weekStart, weekEnd), timeout.Token);
            var parsed = DocumentExtraction.Parse(json, weekStart, weekEnd);

            entity.ExtractionStatus = DocumentExtractionStatusConstants.Succeeded;
            entity.ExtractionJson = DocumentExtraction.Serialize(parsed);
            entity.ExtractedTimestamp = _dateService.CurrentDate;
            entity.ExtractionMessage = parsed.Shifts.Count == 0
                ? "No shifts were found for this week on the scan. Type the hours beside it."
                : "Suggested hours are shown for you to check. Nothing is saved until you press Save.";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Reading a timesheet scan failed");
            entity.ExtractionStatus = DocumentExtractionStatusConstants.Failed;
            entity.ExtractionMessage = "The scan could not be read automatically. It is stored with the timesheet; type the hours beside it.";
        }
    }

    private static TimesheetDocumentModel ToModel(Guid id, string fileName, string contentType, int sizeBytes, DocumentExtractionStatusConstants status, string? message, string? json, LocalDate weekStart)
    {
        SuggestedTimesheetModel? suggestion = null;
        if (status == DocumentExtractionStatusConstants.Succeeded && json is not null)
        {
            // Stored output went through Parse before it was stored; parsing again only turns it into the model.
            var parsed = DocumentExtraction.Parse(json, weekStart, FacilityCalendar.WeekEndOf(weekStart));
            suggestion = new SuggestedTimesheetModel
            {
                SignerName = parsed.SignerName,
                Notes = parsed.Notes,
                Shifts = parsed.Shifts.Select(x => new SuggestedShiftModel
                {
                    Date = x.Date, Start = x.Start, End = x.End, BreakMinutes = x.BreakMinutes, Unit = x.Unit,
                    Confidence = x.Confidence, UncertainFields = x.UncertainFields.ToList(),
                }).ToList(),
            };
        }

        return new TimesheetDocumentModel
        {
            DocumentId = id, FileName = fileName, ContentType = contentType, SizeBytes = sizeBytes,
            ExtractionStatus = status, ExtractionMessage = message, Suggestion = suggestion,
        };
    }

    private async Task<DbEntity.Timesheet> OwnEditableTimesheet(Guid timesheetId)
    {
        var clinicianId = await GetCallerClinicianId();

        var timesheet = await _context.Timesheet.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == timesheetId && x.Assignment.ClinicianId == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.Timesheet));

        if (!timesheet.Status.IsEditable())
            throw new RequestValidationException(nameof(timesheetId), "The timesheet can no longer be edited.");

        return timesheet;
    }
}
