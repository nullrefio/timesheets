namespace Nullref.Timesheets.WebsiteApi.Middleware;

/// <summary>The one owner of global response headers (standards.md §21). The API serves JSON and files, never HTML.</summary>
public class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public Task Invoke(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Cache-Control"] = "no-store";

            // Swagger UI (Development only) needs inline scripts; everything else is locked down.
            if (!context.Request.Path.StartsWithSegments("/api/swagger"))
                headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";

            return Task.CompletedTask;
        });

        return _next(context);
    }
}
