using Nullref.Timesheets.DataStorage.Services.Core.Features.Report.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Report.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Roll-ups for the staff overview")]
public class ReportController : AppControllerBase
{
    public ReportController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "report";
    internal const string SummaryPath = "summary";

    [HttpGet(SummaryPath)]
    [HasPermission(PermissionConstants.TimesheetView)]
    [SwaggerOperation(Summary = "Hours, money, receivables and what needs attention over the last weeks")]
    public async Task<ActionResult<ReportSummaryModel>> GetSummary([FromQuery, Required] ReportSummaryFilterModel filter)
        => Ok(await _mediator.Send(new GetSummaryReportQuery(filter)));
}
