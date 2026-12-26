using Microsoft.AspNetCore.RateLimiting;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Models;
using Nullref.Timesheets.WebsiteApi.Startup;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

/// <summary>
/// Twilio's delivery-status webhook. Anonymous: the <c>X-Twilio-Signature</c> over the exact URL and form fields is the credential, checked in the
/// service, and a bad signature (or Twilio not being configured) is a uniform 404.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Provider callbacks")]
public class TwilioController : AppControllerBase
{
    public TwilioController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "integration/twilio";
    internal const string StatusPath = "status";
    internal const string InboundPath = "inbound";

    [HttpPost(StatusPath)]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [EnableRateLimiting(RateLimitSettings.IntegrationPolicy)]
    [Consumes("application/x-www-form-urlencoded")]
    [SwaggerOperation(Summary = "Receive a Twilio delivery-status callback")]
    public async Task<ActionResult> ExecuteStatusNoReturn()
    {
        var form = await Request.ReadFormAsync();
        var model = new UpdateTwilioStatusModel
        {
            Url = $"{Request.Scheme}://{Request.Host}{Request.Path}",
            Signature = Request.Headers["X-Twilio-Signature"].ToString(),
            Form = form.ToDictionary(x => x.Key, x => x.Value.ToString()),
        };
        await _mediator.Send(new UpdateStatusTwilioWebhookCommand(model));
        return NoContent();
    }

    [HttpPost(InboundPath)]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [EnableRateLimiting(RateLimitSettings.IntegrationPolicy)]
    [Consumes("application/x-www-form-urlencoded")]
    [Produces("text/xml")]
    [SwaggerOperation(Summary = "Receive a text sent to the Twilio number and answer it")]
    public async Task<ActionResult> ExecuteInboundNoReturn()
    {
        var form = await Request.ReadFormAsync();
        var model = new ReceiveTwilioReplyModel
        {
            Url = $"{Request.Scheme}://{Request.Host}{Request.Path}",
            Signature = Request.Headers["X-Twilio-Signature"].ToString(),
            Form = form.ToDictionary(x => x.Key, x => x.Value.ToString()),
        };
        var reply = await _mediator.Send(new ReceiveReplyTwilioWebhookCommand(model));

        // TwiML: an empty <Response/> sends nothing back.
        var xml = string.IsNullOrEmpty(reply.Message)
            ? "<Response/>"
            : $"<Response><Message>{System.Security.SecurityElement.Escape(reply.Message)}</Message></Response>";
        return Content(xml, "text/xml");
    }
}
