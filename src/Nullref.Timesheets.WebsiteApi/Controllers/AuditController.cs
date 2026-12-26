using Nullref.Timesheets.DataStorage.Services.Core.Features.Audit.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Audit.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Who changed what, and when")]
public class AuditController : AppControllerBase
{
    public AuditController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "audit";
    internal const string ExportPath = "export";

    [HttpGet]
    [HasPermission(PermissionConstants.AuditView)]
    [SwaggerOperation(Summary = "Page through the audit trail, newest first; filter to one timesheet, invoice or assignment with entityKind and entityId")]
    public async Task<ActionResult<PaginatedResponseModel<AuditEntryModel>>> GetAuditTrail([FromQuery, Required] AuditQueryModel query)
        => Ok(await _mediator.Send(new ListAuditQuery(query)));

    [HttpGet(ExportPath)]
    [HasPermission(PermissionConstants.AuditView)]
    [Produces("text/csv")]
    [SwaggerOperation(Summary = "The audit trail for the same filters as a CSV file (at most 10,000 rows; the response header X-Truncated says when there were more)")]
    public async Task<ActionResult> GetAuditCsv([FromQuery, Required] AuditQueryModel query)
    {
        var csv = await _mediator.Send(new ExportAuditQuery(query));
        Response.Headers["X-Truncated"] = csv.Truncated ? "true" : "false";
        return File(csv.Content, "text/csv", csv.FileName);
    }
}
