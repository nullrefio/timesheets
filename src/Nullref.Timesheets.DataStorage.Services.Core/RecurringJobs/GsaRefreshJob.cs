using Nullref.Timesheets.DataStorage.Services.Core.Features.GsaPerDiem.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.RecurringJobs;

/// <summary>Refreshes the federal per diem maximums from the GSA Per Diem API. Does nothing until <c>Gsa__ApiKey</c> is set.</summary>
[ScopedLifetime]
public class GsaRefreshJob : RecurringJobBase
{
    private readonly IGsaRefresher _refresher;
    private readonly GsaSettings _settings;

    public GsaRefreshJob(IServiceConfiguration serviceConfiguration, IGsaRefresher refresher, GsaSettings settings)
        : base(serviceConfiguration)
    {
        _refresher = refresher;
        _settings = settings;
    }

    // Mondays at 04:30 UTC. GSA publishes the new fiscal year in the autumn, so weekly keeps the table within a week of the source.
    public override string CronExpression => "0 30 4 * * 1";

    public override async Task Process()
    {
        if (!_settings.IsConfigured)
            return;

        var changed = await _refresher.Refresh();
        _logger.LogInformation("GSA per diem refresh: {Changed} rows written or changed", changed);
    }
}
