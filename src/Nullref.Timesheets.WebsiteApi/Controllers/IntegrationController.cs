using Microsoft.AspNetCore.RateLimiting;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PlacementImport.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PlacementImport.Models;
using Nullref.Timesheets.WebsiteApi.Startup;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

/// <summary>
/// Where another platform reports a placement so a draft assignment appears here (PLAN.md D4). System-to-system: no signed-in user, a shared
/// key in <c>X-Integration-Key</c> instead, and a 404 when no key is configured. It creates or updates a draft assignment and never anything
/// that moves money; staff add the rate card and make it Active.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Placements reported by other platforms (integration key, no sign-in)")]
public class IntegrationController : AppControllerBase
{
    public IntegrationController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "integration";
    internal const string PlacementPath = "placement";

    [HttpPost(PlacementPath)]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [RequireIntegrationKey]
    [EnableRateLimiting(RateLimitSettings.IntegrationPolicy)]
    [SwaggerOperation(Summary = "Report a placement: creates a draft assignment, or updates the dates or cancels one already imported. Repeating a call is safe")]
    public async Task<ActionResult<PlacementImportResultModel>> ExecuteImport([FromBody, Required] SavePlacementModel model)
        => Ok(await _mediator.Send(new ImportPlacementImportCommand(model)));
}
