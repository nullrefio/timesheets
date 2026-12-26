using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.GsaPerDiem.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.GsaPerDiem.Services;

/// <summary>Not a CQRS service: only <c>GsaRefreshJob</c> calls it, so no controller can reach it and it has no generated request.</summary>
public interface IGsaRefresher
{
    /// <summary>Asks GSA for every facility city, for the current and the next fiscal year, and stores what it names. Returns the rows written or changed.</summary>
    Task<int> Refresh(CancellationToken cancellationToken = default);
}

[ScopedLifetime]
public class GsaRefresher : ServiceBase, IGsaRefresher
{
    private readonly IGsaClient _client;

    public GsaRefresher(IServiceConfiguration serviceConfiguration, IGsaClient client)
        : base(serviceConfiguration)
    {
        _client = client.ThrowIfArgumentNull();
    }

    public async Task<int> Refresh(CancellationToken cancellationToken = default)
    {
        var today = LocalDate.FromDateTime(_dateService.CurrentDate);
        var years = new[] { GsaRates.FiscalYearOf(today), GsaRates.FiscalYearOf(today) + 1 };
        var cities = (await _context.Facility.AsNoTracking().Where(x => x.IsActive && x.City != null && x.State != null).Select(x => new { x.City, x.State }).ToListAsync(cancellationToken))
            .Select(x => (City: x.City!.Trim(), State: x.State!.Trim().ToUpperInvariant()))
            .Distinct()
            .ToList();

        var changed = 0;
        foreach (var (city, state) in cities)
        {
            foreach (var year in years)
            {
                try
                {
                    var places = await _client.Fetch(city, state, year, cancellationToken);
                    var name = GsaRates.Normalise(city);
                    foreach (var place in places.Where(x => x.Names.Contains(name)))
                        changed += await Upsert(place, cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    // The next run asks again; the snapshot and the rows already stored keep answering.
                    _logger.LogWarning(exception, "GSA per diem refresh failed for {City}, {State}, FY{Year}", city, state, year);
                }
            }
        }

        return changed;
    }

    private async Task<int> Upsert(GsaRates place, CancellationToken cancellationToken)
    {
        var row = await _context.GsaPerDiem.FirstOrDefaultAsync(x => x.FiscalYear == place.FiscalYear && x.State == place.State && x.Locality == place.Locality, cancellationToken);
        var isNew = row is null;
        row ??= new DbEntity.GsaPerDiem { FiscalYear = place.FiscalYear, State = place.State, Locality = Truncate(place.Locality, DbEntity.GsaPerDiem.MaxLengthValues.Locality) };

        var before = (row.MealsAndIncidentals, row.LodgingJan, row.LodgingFeb, row.LodgingMar, row.LodgingApr, row.LodgingMay, row.LodgingJun, row.LodgingJul, row.LodgingAug, row.LodgingSep, row.LodgingOct, row.LodgingNov, row.LodgingDec);
        row.Counties = place.Counties is null ? null : Truncate(place.Counties, DbEntity.GsaPerDiem.MaxLengthValues.Counties);
        row.MealsAndIncidentals = place.MealsAndIncidentals;
        var l = place.LodgingByMonth;
        (row.LodgingJan, row.LodgingFeb, row.LodgingMar, row.LodgingApr, row.LodgingMay, row.LodgingJun) = (l[0], l[1], l[2], l[3], l[4], l[5]);
        (row.LodgingJul, row.LodgingAug, row.LodgingSep, row.LodgingOct, row.LodgingNov, row.LodgingDec) = (l[6], l[7], l[8], l[9], l[10], l[11]);
        row.RefreshedTimestamp = _dateService.CurrentDate;

        if (isNew)
            _context.GsaPerDiem.Add(row);

        await _context.SaveChangesAsync(cancellationToken);
        var after = (row.MealsAndIncidentals, row.LodgingJan, row.LodgingFeb, row.LodgingMar, row.LodgingApr, row.LodgingMay, row.LodgingJun, row.LodgingJul, row.LodgingAug, row.LodgingSep, row.LodgingOct, row.LodgingNov, row.LodgingDec);
        return isNew || before != after ? 1 : 0;
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
