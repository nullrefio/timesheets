using System.Text.Json;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.WebsiteApi.Models;

namespace Nullref.Timesheets.WebsiteApi.Middleware;

/// <summary>
/// The one place exceptions become HTTP responses (standards.md §17). Services throw; they never return a status code.
/// </summary>
/// <remarks>
/// 404 not found, 409 exists or in use, 422 a rule rejected the request, 401 no valid account, 403 not allowed,
/// 423 stale token, 400 a malformed request, 500 anything else (with a generic body and the full error in the log only).
/// Expected outcomes log at Debug; unhandled ones at Error. Paths are logged through <see cref="PathRedactor"/>.
/// </remarks>
public class ExceptionHandlerMiddleware
{
    private static readonly JsonSerializerOptions s_json = new(JsonSerializerDefaults.Web);

    private readonly RequestDelegate _next;
    private readonly ILogger _logger;

    public ExceptionHandlerMiddleware(RequestDelegate next, ILoggerFactory loggerFactory)
    {
        _next = next;
        _logger = loggerFactory.CreateLogger<ExceptionHandlerMiddleware>();
    }

    public async Task Invoke(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception exception) when (!context.Response.HasStarted)
        {
            await Write(context, exception);
        }
    }

    private async Task Write(HttpContext context, Exception exception)
    {
        var path = PathRedactor.Redact(context.Request.Path.Value);
        var traceId = context.TraceIdentifier;

        ErrorMessageResponseModel body;
        switch (exception)
        {
            case EntityNotFoundException:
                body = Simple(404, "Not found", null, traceId);
                _logger.LogDebug("404 {Path}: {Message}", path, exception.Message);
                break;
            case EntityExistsException:
            case EntityInUseException:
                body = Simple(409, "Conflict", exception.Message, traceId);
                _logger.LogDebug("409 {Path}: {Message}", path, exception.Message);
                break;
            case RequestValidationException validation:
                body = Unprocessable(validation, traceId);
                _logger.LogDebug("422 {Path}: {Message}", path, body.Detail);
                break;
            case UnauthorizedException:
                body = Simple(401, "Unauthorized", null, traceId);
                _logger.LogDebug("401 {Path}", path);
                break;
            case ForbiddenException:
                body = Simple(403, "Forbidden", null, traceId);
                _logger.LogDebug("403 {Path}", path);
                break;
            case InvalidTokenException:
                body = Simple(423, "Sign in again", null, traceId);
                _logger.LogDebug("423 {Path}", path);
                break;
            case BadHttpRequestException bad:
                body = Simple(400, "Bad request", bad.Message, traceId);
                _logger.LogDebug("400 {Path}: {Message}", path, bad.Message);
                break;
            default:
                body = Simple(500, "Unexpected error", "An unexpected error occurred. Quote the trace id if you contact support.", traceId);
                _logger.LogError(exception, "Unhandled exception on {Path} (trace {TraceId})", path, traceId);
                break;
        }

        context.Response.Clear();
        context.Response.StatusCode = body.Status;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(JsonSerializer.Serialize(body, body.GetType(), s_json));
    }

    private static ErrorMessageResponseModel Simple(int status, string title, string? detail, string traceId)
        => new() { Status = status, Title = title, Detail = detail, TraceId = traceId };

    private static UnprocessableEntityResponseModel Unprocessable(RequestValidationException exception, string traceId)
    {
        var errors = exception.Errors?.ToDictionary(
                x => x.Key,
                x => x.Value.Select(e => e.Message).ToList())
            ?? [];

        // `new RequestValidationException(key, message)` fills Errors but leaves Message at the framework default
        // ("Exception of type '...' was thrown."), which must never reach a person. Use the first rule message instead.
        var detail = exception.Message;
        if (string.IsNullOrWhiteSpace(detail) || detail.StartsWith("Exception of type ", StringComparison.Ordinal))
            detail = errors.Values.SelectMany(x => x).FirstOrDefault() ?? "The request was rejected.";

        return new UnprocessableEntityResponseModel
        {
            Status = 422,
            Title = "The request was rejected",
            Detail = detail,
            TraceId = traceId,
            Errors = errors,
        };
    }
}

public static class ExceptionHandlerExtensions
{
    /// <summary>Register after <c>UseDeveloperExceptionPage</c> so a mapped exception is not swallowed into a developer page.</summary>
    public static IApplicationBuilder ConfigureExceptionHandler(this IApplicationBuilder app)
        => app.UseMiddleware<ExceptionHandlerMiddleware>();
}
