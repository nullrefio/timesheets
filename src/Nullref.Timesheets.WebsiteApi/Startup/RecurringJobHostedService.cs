using Nullref.Timesheets.DataStorage.Services.Core.RecurringJobs;

namespace Nullref.Timesheets.WebsiteApi.Startup;

/// <summary>Bound from the <c>RecurringJobs</c> section.</summary>
public class RecurringJobSettings
{
    /// <summary>Off in tests and in a second API instance that should not run jobs.</summary>
    public bool Enabled { get; set; } = true;
}

/// <summary>
/// Runs every <see cref="RecurringJobBase"/> when its cron expression is due. The platform feed has no scheduler package,
/// so this is the whole scheduler: a singleton that takes only <see cref="IServiceScopeFactory"/>, wakes once a minute,
/// and opens a fresh DI scope per job (standards.md §22, "a simple platform may use a hosted service with a PeriodicTimer").
/// A job is built with <c>ActivatorUtilities</c> inside that scope: it has no interface, so the attribute installer does not register it by type.
/// A failing job is logged and does not stop the others or the next tick. Run one API instance with jobs enabled:
/// there is no leader election, so two instances would both send a daily reminder.
/// </summary>
public class RecurringJobHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RecurringJobSettings _settings;
    private readonly ILogger _logger;
    private readonly List<(Type Type, CronSchedule Schedule)> _jobs;

    public RecurringJobHostedService(IServiceScopeFactory scopeFactory, RecurringJobSettings settings, ILoggerFactory loggerFactory)
    {
        _scopeFactory = scopeFactory;
        _settings = settings;
        _logger = loggerFactory.CreateLogger<RecurringJobHostedService>();
        _jobs = DiscoverJobs(scopeFactory);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_settings.Enabled)
        {
            _logger.LogInformation("Recurring jobs are disabled (RecurringJobs:Enabled = false)");
            return;
        }

        _logger.LogInformation("Recurring jobs: {Count} registered", _jobs.Count);

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
            await RunDue(DateTime.UtcNow, stoppingToken);
    }

    /// <summary>Runs the jobs whose schedule matches the minute containing <paramref name="utc"/>. Public so a test can drive it.</summary>
    public async Task RunDue(DateTime utc, CancellationToken cancellationToken)
    {
        foreach (var (type, schedule) in _jobs.Where(x => x.Schedule.IsDue(utc)))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var job = (RecurringJobBase)ActivatorUtilities.CreateInstance(scope.ServiceProvider, type);
                _logger.LogInformation("Running recurring job {Job}", type.Name);
                await job.Process();
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(exception, "Recurring job {Job} failed", type.Name);
            }
        }
    }

    /// <summary>Where jobs are looked for: the core services and each integration project that schedules its own work.</summary>
    private static readonly System.Reflection.Assembly[] JobAssemblies =
    [
        typeof(RecurringJobBase).Assembly,
        typeof(Nullref.Timesheets.Integrations.Hirehub.Jobs.HirehubPlacementSyncJob).Assembly,
    ];

    private static List<(Type, CronSchedule)> DiscoverJobs(IServiceScopeFactory scopeFactory)
    {
        var types = JobAssemblies.SelectMany(x => x.GetTypes())
            .Where(x => x is { IsAbstract: false, IsClass: true } && typeof(RecurringJobBase).IsAssignableFrom(x))
            .ToList();

        var result = new List<(Type, CronSchedule)>();
        using var scope = scopeFactory.CreateScope();
        foreach (var type in types)
        {
            var job = (RecurringJobBase)ActivatorUtilities.CreateInstance(scope.ServiceProvider, type);
            result.Add((type, CronSchedule.Parse(job.CronExpression)));
        }

        return result;
    }
}
