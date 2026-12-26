using Microsoft.AspNetCore.RateLimiting;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;
using Nullref.Timesheets.WebsiteApi.Startup;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

/// <summary>
/// Stripe's webhook. Anonymous: the <c>Stripe-Signature</c> over the exact payload is the credential, checked in the service, and a bad signature (or
/// Stripe not being configured) is a uniform 404.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Provider callbacks")]
public class StripeController : AppControllerBase
{
    public StripeController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "integration/stripe";
    internal const string EventPath = "event";

    [HttpPost(EventPath)]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [EnableRateLimiting(RateLimitSettings.IntegrationPolicy)]
    [Consumes("application/json")]
    [SwaggerOperation(Summary = "Receive a Stripe event (a payment page was paid)")]
    public async Task<ActionResult> ExecuteEventNoReturn()
    {
        using var reader = new StreamReader(Request.Body);
        var model = new ReceiveStripeEventModel
        {
            Payload = await reader.ReadToEndAsync(),
            Signature = Request.Headers["Stripe-Signature"].ToString(),
        };
        await _mediator.Send(new ReceiveStripeWebhookCommand(model));
        return NoContent();
    }
}
