using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Nullref.Timesheets.WebsiteApi.Startup;

/// <summary>
/// Guards a system-to-system endpoint with the shared key in <see cref="IntegrationSettings.HeaderName"/>. With no usable key configured the
/// endpoint does not exist (404), so a default install exposes nothing. The comparison is on SHA-256 hashes in constant time, so neither the
/// key's length nor its prefix leaks through timing.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class RequireIntegrationKeyAttribute : Attribute, IAsyncActionFilter
{
    public Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var settings = context.HttpContext.RequestServices.GetRequiredService<IntegrationSettings>();
        if (!settings.IsEnabled)
        {
            context.Result = new NotFoundResult();
            return Task.CompletedTask;
        }

        var supplied = context.HttpContext.Request.Headers[IntegrationSettings.HeaderName].ToString();
        if (!Matches(settings.ApiKey, supplied))
        {
            context.Result = new ObjectResult(new ProblemDetails { Status = StatusCodes.Status401Unauthorized, Title = "Unauthorized", Detail = "The integration key is missing or wrong." })
            {
                StatusCode = StatusCodes.Status401Unauthorized,
            };
            return Task.CompletedTask;
        }

        return next();
    }

    internal static bool Matches(string expected, string supplied)
        => CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(expected)), SHA256.HashData(Encoding.UTF8.GetBytes(supplied)));
}
