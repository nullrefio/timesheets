using Microsoft.AspNetCore.RateLimiting;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Queries;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Models;
using Nullref.Timesheets.WebsiteApi.Startup;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

/// <summary>
/// The emailed private link (PLAN.md D3): a facility approver approves or rejects one timesheet without signing in.
/// Anonymous and rate limited. The token is a bearer credential in the URL path, so request and error logs redact it
/// (<see cref="Middleware.PathRedactor"/>). An unknown, expired or used token is a uniform 404.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("The private approval link (no sign-in)")]
public class ApprovalLinkController : AppControllerBase
{
    public ApprovalLinkController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "approval-link";
    internal const string ApprovePath = "approve";
    internal const string RejectPath = "reject";

    [HttpGet("{token}")]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [EnableRateLimiting(RateLimitSettings.ApprovalLinkPolicy)]
    [SwaggerOperation(Summary = "Get the timesheet a private approval link is for")]
    public async Task<ActionResult<TimesheetModel>> GetApprovalLink([FromRoute, Required, StringLength(200)] string token)
        => Ok(await _mediator.Send(new FindApprovalLinkQuery(token)));

    [HttpPost($"{{token}}/{ApprovePath}")]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [EnableRateLimiting(RateLimitSettings.ApprovalLinkPolicy)]
    [SwaggerOperation(Summary = "Approve the timesheet with a private approval link (single use)")]
    public async Task<ActionResult<TimesheetModel>> ExecuteApprove([FromRoute, Required, StringLength(200)] string token, [FromBody, Required] ApproveTimesheetModel model)
        => Ok(await _mediator.Send(new ApproveApprovalLinkCommand(token, model)));

    [HttpPost($"{{token}}/{RejectPath}")]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [EnableRateLimiting(RateLimitSettings.ApprovalLinkPolicy)]
    [SwaggerOperation(Summary = "Reject the timesheet with a private approval link, with a reason (single use)")]
    public async Task<ActionResult<TimesheetModel>> ExecuteReject([FromRoute, Required, StringLength(200)] string token, [FromBody, Required] RejectModel model)
        => Ok(await _mediator.Send(new RejectApprovalLinkCommand(token, model)));
}
