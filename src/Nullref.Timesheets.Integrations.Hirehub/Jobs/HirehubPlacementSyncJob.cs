using Nullref.Timesheets.DataStorage.Services.Core.RecurringJobs;
using Nullref.Timesheets.Integrations.Hirehub.Services;

namespace Nullref.Timesheets.Integrations.Hirehub.Jobs;

/// <summary>Polls HireHub for placement changes and applies them to imported assignments (PLAN.md step 17). Does nothing until Hirehub is configured.</summary>
[ScopedLifetime]
public class HirehubPlacementSyncJob : RecurringJobBase
{
    private readonly IHirehubPlacementSyncService _syncService;
    private readonly HirehubSettings _settings;

    public HirehubPlacementSyncJob(IServiceConfiguration serviceConfiguration, IHirehubPlacementSyncService syncService, HirehubSettings settings)
        : base(serviceConfiguration)
    {
        _syncService = syncService;
        _settings = settings;
    }

    // Every 15 minutes, on the quarter hour (UTC).
    public override string CronExpression => "0 */15 * * * *";

    public override async Task Process()
    {
        if (!_settings.IsConfigured)
            return;

        var since = new DateTimeOffset(_dateService.CurrentDate, TimeSpan.Zero).AddHours(-_settings.LookbackHours);
        var result = await _syncService.Sync(since);
        if (!result.Succeeded)
            _logger.LogWarning("HireHub placement sync ended early: {Error}", result.Error);
    }
}
