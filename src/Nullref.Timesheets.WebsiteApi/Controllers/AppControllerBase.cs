using System.Net.Mime;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

/// <summary>
/// The base of every controller: sign-in required unless an action says otherwise, JSON in and out, never cached.
/// Controllers are thin (standards.md §15): one <c>_mediator.Send</c>, no business logic, no database context, no try/catch.
/// </summary>
[Authorize]
[ApiController]
[ApiVersion("1")]
[Consumes(MediaTypeNames.Application.Json)]
[Produces(MediaTypeNames.Application.Json)]
[ResponseCache(NoStore = true)]
public abstract class AppControllerBase : ControllerBase
{
    protected readonly ILogger _logger;
    protected readonly IMediator _mediator;

    protected AppControllerBase(ILoggerFactory loggerFactory, IMediator mediator)
    {
        _logger = loggerFactory.ThrowIfArgumentNull().CreateLogger(GetType().Name);
        _mediator = mediator.ThrowIfArgumentNull();
    }

    /// <summary>201 with the created model. There is no <c>Location</c> header: the models carry their own ids.</summary>
    protected ActionResult<T> CreatedModel<T>(T value) => StatusCode(StatusCodes.Status201Created, value);
}
