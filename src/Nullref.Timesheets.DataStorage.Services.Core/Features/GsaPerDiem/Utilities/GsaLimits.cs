using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.GsaPerDiem.Utilities;

/// <summary>Finds the federal maximums for a facility's city and a date: a table row, else the built-in snapshot, else the standard rate.</summary>
public static class GsaLimits
{
    public static async Task<GsaRates> Resolve(DataContext context, string? state, string? city, LocalDate date)
    {
        var fiscalYear = GsaRates.FiscalYearOf(date);
        var code = state?.Trim().ToUpperInvariant() ?? string.Empty;
        var name = GsaRates.Normalise(city ?? string.Empty);

        if (code.Length == 2 && name.Length > 0)
        {
            var rows = (await context.GsaPerDiem.AsNoTracking().Where(x => x.State == code).ToListAsync()).Select(GsaRates.FromEntity).ToList();
            var found = Pick(rows, name, fiscalYear) ?? Pick(GsaSnapshot.Places.Where(x => x.State == code).ToList(), name, fiscalYear);
            if (found is not null)
                return found;
        }

        return GsaSnapshot.Standard(GsaSnapshot.FiscalYear);
    }

    /// <summary>The place's rate for the year asked about, else the newest year on file (GSA publishes a year ahead of time only once it is final).</summary>
    private static GsaRates? Pick(List<GsaRates> candidates, string name, int fiscalYear)
    {
        var forPlace = candidates.Where(x => x.Names.Contains(name)).ToList();
        return forPlace.FirstOrDefault(x => x.FiscalYear == fiscalYear)
               ?? forPlace.Where(x => x.FiscalYear < fiscalYear).OrderByDescending(x => x.FiscalYear).FirstOrDefault();
    }
}
