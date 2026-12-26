using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PlacementImport.Services;
using Nullref.Timesheets.Integrations.Hirehub.Models;

namespace Nullref.Timesheets.Integrations.Hirehub.Services;

public interface IHirehubPlacementSyncService
{
    /// <summary>Applies every placement HireHub changed at or after <paramref name="since"/> to the assignments already imported. Never throws for a HireHub failure.</summary>
    Task<HirehubSyncResult> Sync(DateTimeOffset since, CancellationToken cancellationToken = default);
}

/// <summary>
/// Keeps imported assignments in step with HireHub: an extension moves the end date later, an early end moves it earlier, a cancellation
/// cancels a draft that has no timesheets. It does <b>not</b> create assignments: the feed has no facility, so a placement is created by
/// <c>POST /api/v1/integration/placement</c> from the platform that knows the facility. A placement that was never reported there is counted
/// as <c>NotImported</c> so staff can see it is waiting.
/// </summary>
/// <remarks>
/// Stateless, like the recruiting side: no cursor is stored. Each poll looks back <see cref="HirehubSettings.LookbackHours"/> and applying a
/// change twice is a no-op, so an outage heals itself on the next poll inside that window.
/// </remarks>
[ScopedLifetime]
public class HirehubPlacementSyncService : IHirehubPlacementSyncService
{
    private const int MaxPages = 50;

    private readonly IHirehubPlacementClient _client;
    private readonly IPlacementChangeApplier _importService;
    private readonly HirehubSettings _settings;
    private readonly ILogger<HirehubPlacementSyncService> _logger;

    public HirehubPlacementSyncService(
        IHirehubPlacementClient client, IPlacementChangeApplier importService, HirehubSettings settings, ILogger<HirehubPlacementSyncService> logger)
    {
        _client = client;
        _importService = importService;
        _settings = settings;
        _logger = logger;
    }

    public async Task<HirehubSyncResult> Sync(DateTimeOffset since, CancellationToken cancellationToken = default)
    {
        if (!_settings.IsConfigured)
            return HirehubSyncResult.Off;

        int examined = 0, updated = 0, unchanged = 0, notImported = 0, skipped = 0;

        try
        {
            for (var page = 1; page <= MaxPages; page++)
            {
                var feed = await _client.GetChanges(since, page, cancellationToken);

                foreach (var item in feed.Items)
                {
                    examined++;
                    var result = await _importService.ApplyChange(
                        HirehubSettings.SourceName,
                        item.ApplicationExternalId,
                        LocalDate.FromDateOnly(item.StartDate),
                        LocalDate.FromDateOnly(item.EndDate),
                        item.IsCancelled);

                    switch (result.Outcome)
                    {
                        case PlacementImportOutcomeConstants.Updated or PlacementImportOutcomeConstants.Created:
                            updated++;
                            break;
                        case PlacementImportOutcomeConstants.Unchanged:
                            unchanged++;
                            break;
                        default:
                            if (result.Code == "not_imported") notImported++;
                            else skipped++;
                            break;
                    }
                }

                if (!feed.HasMore)
                    break;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or System.Text.Json.JsonException or TaskCanceledException)
        {
            if (cancellationToken.IsCancellationRequested) throw;
            // Not a code path to retry in a loop: the next scheduled poll is the retry. The message is HireHub's status line, not a secret.
            _logger.LogWarning(ex, "HireHub placement poll failed after {Examined} placements", examined);
            return new HirehubSyncResult { Examined = examined, Updated = updated, Unchanged = unchanged, NotImported = notImported, Skipped = skipped, Error = ex.Message };
        }

        _logger.LogInformation(
            "HireHub placements: {Examined} examined, {Updated} updated, {Unchanged} unchanged, {NotImported} not imported, {Skipped} skipped",
            examined, updated, unchanged, notImported, skipped);

        return new HirehubSyncResult { Examined = examined, Updated = updated, Unchanged = unchanged, NotImported = notImported, Skipped = skipped };
    }
}
