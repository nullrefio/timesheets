using Nullref.Timesheets.DataStorage.Services.Core.Features.GsaPerDiem.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Senders;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using NodaTime;
using NodaTime.Serialization.SystemTextJson;
using Nullref.Common.Caching;
using Nullref.Common.DependencyInjection;
using Nullref.Common.SwaggerConfiguration;
using Nullref.EFCore.Extensions;
using Nullref.Timesheets.DataStorage;
using Nullref.Timesheets.DataStorage.Services.Core;
using Nullref.Timesheets.Integrations.Ai;
using Nullref.Timesheets.Integrations.Geolocation;
using Nullref.Timesheets.Integrations.Hirehub;
using Nullref.Timesheets.Integrations.Payments;
using Nullref.Timesheets.Integrations.Hirehub.Services;
using Nullref.Timesheets.WebsiteApi.Binding;

namespace Nullref.Timesheets.WebsiteApi.Startup;

/// <summary>
/// Everything the host registers, grouped by concern. Business services are not listed here: they carry
/// <c>[ScopedLifetime]</c> and <c>InstallServicesAllAssemblies</c> finds them (standards.md §13).
/// </summary>
public static class ApiServiceExtensions
{
    public static IServiceCollection AddTimesheetsSettings(this IServiceCollection services, IConfiguration configuration)
    {
        var jwt = configuration.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();

        // Fail at boot rather than sign with an empty key; an empty audience makes every call after login a 401 (see JwtSettings).
        if (string.IsNullOrWhiteSpace(jwt.SigningKey) || jwt.SigningKey.Length < 32)
            throw new InvalidOperationException("Jwt:SigningKey is not configured (at least 32 characters). Set Jwt__SigningKey.");
        if (string.IsNullOrWhiteSpace(jwt.Issuer) || string.IsNullOrWhiteSpace(jwt.Audience))
            throw new InvalidOperationException("Jwt:Issuer and Jwt:Audience must both be configured.");

        services.AddSingleton(jwt);
        services.AddSingleton(configuration.GetSection("ApprovalLink").Get<ApprovalLinkSettings>() ?? new ApprovalLinkSettings());
        services.AddSingleton(configuration.GetSection("Invoice").Get<InvoiceSettings>() ?? new InvoiceSettings());
        services.AddPaymentsIntegration(
            configuration.GetSection("Stripe").Get<StripeSettings>() ?? new StripeSettings(),
            configuration.GetSection("QuickBooks").Get<QuickBooksSettings>() ?? new QuickBooksSettings());
        services.AddSingleton(configuration.GetSection("Notification").Get<NotificationSettings>() ?? new NotificationSettings());
        services.AddNotificationSenders();
        services.AddHirehubIntegration(configuration.GetSection("Hirehub").Get<HirehubSettings>() ?? new HirehubSettings());
        services.AddGeolocationIntegration(configuration.GetSection("Geolocation").Get<GeolocationSettings>() ?? new GeolocationSettings());
        services.AddGsaIntegration(configuration.GetSection("Gsa").Get<GsaSettings>() ?? new GsaSettings());
        services.AddAiIntegration(configuration.GetSection("Ai").Get<AiSettings>() ?? new AiSettings());
        services.AddSingleton(configuration.GetSection("Integration").Get<IntegrationSettings>() ?? new IntegrationSettings());
        services.AddSingleton(configuration.GetSection("RateLimit").Get<RateLimitSettings>() ?? new RateLimitSettings());
        services.AddSingleton(configuration.GetSection("RecurringJobs").Get<RecurringJobSettings>() ?? new RecurringJobSettings());
        return services;
    }

    public static IServiceCollection AddTimesheetsData(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("ConnectionStrings:Default is not configured. Set ConnectionStrings__Default.");

        services.AddSingleton<IContextStartup>(new ContextStartup(null));
        services.AddDbContext<DataContext>(options => options.UseTimesheetsNpgsql(connectionString));
        return services;
    }

    /// <summary>Attribute-registered services, MediatR handlers, the user context and the clock and cache.</summary>
    public static IServiceCollection AddTimesheetsServices(this IServiceCollection services, IConfiguration configuration)
    {
        var assemblies = typeof(ServiceBase).Assembly.ToAssemblies()
            .Include<ServiceBase>()
            .Include<HirehubPlacementSyncService>()
            .Include<Program>();

        services.InstallServicesAllAssemblies(configuration, assemblies);
        services.AddMediatR(typeof(ServiceBase).Assembly);

        // ONE instance serves both the middleware that writes the caller and the services that read it.
        services.AddScoped<UserContextModel>();
        services.AddScoped<IUserContextService>(sp => sp.GetRequiredService<UserContextModel>());

        services.AddHttpContextAccessor();
        services.TryAddSingletonIfMissing<IDateService>(() => new DateService());
        services.TryAddSingletonIfMissing<ICacheProvider>(() => new MemoryCacheProvider());
        return services;
    }

    public static IServiceCollection AddTimesheetsAuthentication(this IServiceCollection services)
    {
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        // Bound from the settings singleton so tests and deployments change the key in one place.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<JwtSettings>((options, jwt) =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(1),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                };
            });

        services.AddAuthorization();
        return services;
    }

    public static IServiceCollection AddTimesheetsRateLimiting(this IServiceCollection services, RateLimitSettings settings)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                RateLimitPartition.GetFixedWindowLimiter(Client(context), _ => Window(settings.GlobalPerMinute)));

            options.AddPolicy(RateLimitSettings.ApprovalLinkPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter("approval:" + Client(context), _ => Window(settings.ApprovalLinkPerMinute)));

            options.AddPolicy(RateLimitSettings.IntegrationPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter("integration:" + Client(context), _ => Window(settings.IntegrationPerMinute)));

            options.AddPolicy(RateLimitSettings.RecoveryPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter("recovery:" + Client(context), _ => Window(settings.RecoveryPerMinute)));

            options.AddPolicy(RateLimitSettings.LoginPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter("login:" + Client(context), _ => Window(settings.LoginPerMinute)));
        });
        return services;
    }

    public static IMvcBuilder AddTimesheetsControllers(this IServiceCollection services)
    {
        return services
            .AddControllers()
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
                options.JsonSerializerOptions.ConfigureForNodaTime(DateTimeZoneProviders.Tzdb);
            })
            .AddMvcOptions(options => options.ModelBinderProviders.Insert(0, new NodaTimeModelBinderProvider()))
            .AddApplicationPart(typeof(Program).Assembly);
    }

    public static IServiceCollection AddTimesheetsSwagger(this IServiceCollection services)
    {
        services.AddApiVersioning(options =>
        {
            options.DefaultApiVersion = new Microsoft.AspNetCore.Mvc.ApiVersion(1, 0);
            options.AssumeDefaultVersionWhenUnspecified = true;
            options.ReportApiVersions = false;
        });
        services.AddVersionedApiExplorer(options =>
        {
            options.GroupNameFormat = "'v'VVV";
            options.SubstituteApiVersionInUrl = true;
        });

        services.Configure(
            new SwaggerInfo
            {
                Title = "Nullref Timesheets API",
                ApiVersion = "v1",
                Description = "Time capture, approval, invoicing and payroll export. Gross amounts only.",
                Company = "Nullref",
                CompanyUrl = "https://nullref.io",
                Email = "cdavis@nullref.io",
                ContactUrl = "https://nullref.io",
                TermsUrl = "https://nullref.io",
                AppVersion = "1.0.0",
                AllowAuthorization = true,
                EnableAnnotationsForInheritance = true,
                EnableAnnotationsForPolymorphism = true,
                ForceDateTimeOffsetToUtc = true,
            },
            _ =>
            {
                // NodaTime schemas are already configured by SwaggerSetup.Configure; configuring them again throws on a duplicate key.
            });

        return services;
    }

    private static string Client(HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static FixedWindowRateLimiterOptions Window(int perMinute) => new()
    {
        PermitLimit = Math.Max(1, perMinute),
        Window = TimeSpan.FromMinutes(1),
        QueueLimit = 0,
        AutoReplenishment = true,
    };

    private static void TryAddSingletonIfMissing<T>(this IServiceCollection services, Func<T> create)
        where T : class
    {
        if (!services.Any(x => x.ServiceType == typeof(T)))
            services.AddSingleton(create());
    }
}
