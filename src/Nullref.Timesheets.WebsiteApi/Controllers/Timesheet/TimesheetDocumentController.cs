using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Queries;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Utilities;

namespace Nullref.Timesheets.WebsiteApi.Controllers.Timesheet;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("The facility's paper timesheet, kept with the week")]
public class TimesheetDocumentController : AppControllerBase
{
    public TimesheetDocumentController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = $"{TimesheetController.ControllerMainPath}/{{timesheetId:guid}}/document";

    [HttpGet]
    [HasPermission(PermissionConstants.TimesheetView, PermissionConstants.TimesheetRecord, PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "List a timesheet's scans, with any hours the reader suggests from them")]
    public async Task<ActionResult<List<TimesheetDocumentModel>>> GetDocuments([FromRoute, Required] Guid timesheetId)
        => Ok(await _mediator.Send(new ListTimesheetDocumentQuery(timesheetId)));

    /// <summary>The one place this controller does more than forward: the multipart file becomes bytes, with the boundary checks (present, not empty, not oversized).</summary>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [RequestSizeLimit(DocumentFiles.MaxBytes + 1024 * 1024)]
    [SwaggerOperation(Summary = "Attach a scan of the facility's paper timesheet (PDF, JPG, PNG or HEIC, up to 10 MB). It is read when a reader is configured; nothing is saved as a shift")]
    public async Task<ActionResult<TimesheetDocumentModel>> CreateDocument([FromRoute, Required] Guid timesheetId, IFormFile file)
    {
        if (file is null || file.Length == 0)
            throw new BadHttpRequestException("The scan file is missing or empty.");
        if (file.Length > DocumentFiles.MaxBytes)
            throw new BadHttpRequestException($"The scan is larger than {DocumentFiles.MaxBytes / (1024 * 1024)} MB.");

        await using var stream = file.OpenReadStream();
        using var buffer = new MemoryStream((int)file.Length);
        await stream.CopyToAsync(buffer);

        var model = new AddTimesheetDocumentModel
        {
            FileName = Path.GetFileName(file.FileName),
            ContentType = file.ContentType,
            Content = buffer.ToArray(),
        };

        return CreatedModel(await _mediator.Send(new AddTimesheetDocumentCommand(timesheetId, model)));
    }

    [HttpGet($"{{{nameof(documentId)}:guid}}")]
    [Produces("application/pdf", "image/jpeg", "image/png", "image/heic")]
    [HasPermission(PermissionConstants.TimesheetView, PermissionConstants.TimesheetRecord, PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "Download a scan")]
    public async Task<ActionResult> GetFileDocument([FromRoute, Required] Guid timesheetId, [FromRoute, Required] Guid documentId)
    {
        var document = await _mediator.Send(new GetContentTimesheetDocumentQuery(timesheetId, documentId));
        return File(document.Content, document.ContentType, document.FileName);
    }

    [HttpDelete($"{{{nameof(documentId)}:guid}}")]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Remove a scan")]
    public async Task<ActionResult> DeleteDocument([FromRoute, Required] Guid timesheetId, [FromRoute, Required] Guid documentId)
    {
        await _mediator.Send(new DeleteTimesheetDocumentCommand(timesheetId, documentId));
        return NoContent();
    }
}
