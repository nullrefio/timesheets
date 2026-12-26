using System.Globalization;
using Microsoft.AspNetCore.HttpOverrides;
using Nullref.Timesheets.WebsiteApi.Middleware;
using Nullref.Timesheets.WebsiteApi.Startup;
using Serilog;
using Serilog.Events;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("en-US");
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("en-US");

Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext(), preserveStaticLogger: true);

    var rateLimits = builder.Configuration.GetSection("RateLimit").Get<RateLimitSettings>() ?? new RateLimitSettings();

    builder.Services
        .AddTimesheetsSettings(builder.Configuration)
        .AddTimesheetsData(builder.Configuration)
        .AddTimesheetsServices(builder.Configuration)
        .AddTimesheetsAuthentication()
        .AddTimesheetsRateLimiting(rateLimits)
        .AddTimesheetsSwagger();

    builder.Services.AddTimesheetsControllers();
    builder.Services.AddHostedService<RecurringJobHostedService>();

    var app = builder.Build();

    // Behind a reverse proxy the client address is the forwarded one; the rate limiter and the user context read it.
    app.UseForwardedHeaders(new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto });

    app.UseSerilogRequestLogging(options =>
    {
        // The approval token is a bearer credential in the URL path: log a redacted path, never the real one.
        options.GetMessageTemplateProperties = (httpContext, _, elapsedMs, statusCode) =>
        [
            new Serilog.Events.LogEventProperty("RequestMethod", new ScalarValue(httpContext.Request.Method)),
            new Serilog.Events.LogEventProperty("RequestPath", new ScalarValue(PathRedactor.Redact(httpContext.Request.Path.Value))),
            new Serilog.Events.LogEventProperty("StatusCode", new ScalarValue(statusCode)),
            new Serilog.Events.LogEventProperty("Elapsed", new ScalarValue(elapsedMs)),
        ];
    });

    if (app.Environment.IsDevelopment())
        app.UseDeveloperExceptionPage();

    // Registered AFTER the developer page so a mapped exception is not swallowed into a generic 500 page.
    app.ConfigureExceptionHandler();
    app.UseMiddleware<SecurityHeadersMiddleware>();

    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI(o => { o.RoutePrefix = "api/swagger"; o.SwaggerEndpoint("/swagger/v1/swagger.json", "Nullref Timesheets API v1"); });
    }
    else
    {
        // The contract is still served (the website's client is generated from it) but without the UI.
        app.UseSwagger();
    }

    app.UseRouting();
    app.UseRateLimiter();
    app.UseAuthentication();
    app.UseMiddleware<UserContextMiddleware>();
    app.UseAuthorization();
    app.MapControllers();

    await app.RunAsync();
    return 0;
}
catch (Exception exception) when (exception is not HostAbortedException)
{
    Log.Fatal(exception, "Host terminated unexpectedly");
    return 1;
}
finally
{
    Log.CloseAndFlush();
}

/// <summary>Makes the entry point visible to <c>WebApplicationFactory&lt;Program&gt;</c> in the test projects.</summary>
public partial class Program
{
}
