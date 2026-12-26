namespace Nullref.Timesheets.DataStorage.Services.Core.Features.GsaPerDiem.Utilities;

/// <summary>
/// The federal per diem maximums the app can answer with before the GSA Per Diem API has been asked: the standard rate and the places the demo facilities are in,
/// for fiscal year 2026 (1 October 2025 to 30 September 2026). A <c>gsa_per_diem</c> row for the same year, state and place replaces an entry.
/// Sources: the GSA Per Diem API and the Federal Register notice of 19 August 2025 for the standard rate ($110 lodging, $68 M&amp;IE).
/// // TODO(next-phase): the Phoenix row was copied from a published mirror of the GSA table; the refresh job replaces it once Gsa__ApiKey is set.
/// </summary>
public static class GsaSnapshot
{
    public const int FiscalYear = 2026;

    /// <summary>What GSA allows anywhere it names no rate of its own.</summary>
    public static GsaRates Standard(int fiscalYear) => new(fiscalYear, string.Empty, "Standard rate", null, 68m, Enumerable.Repeat(110m, 12).ToList());

    public static readonly IReadOnlyList<GsaRates> Places =
    [
        new(2026, "IL", "Chicago", "Cook / Lake", 92m, [142m, 142m, 142m, 234m, 234m, 234m, 202m, 202m, 223m, 223m, 223m, 142m]),
        new(2026, "IA", "Des Moines", "Polk", 80m, [121m, 121m, 121m, 121m, 121m, 121m, 121m, 121m, 121m, 121m, 121m, 121m]),
        new(2026, "NY", "New York City", "Bronx / Kings / New York / Queens / Richmond", 92m, [179m, 179m, 281m, 281m, 281m, 281m, 237m, 237m, 342m, 342m, 342m, 342m]),
        new(2026, "MA", "Boston / Cambridge", "Suffolk, city of Cambridge", 92m, [209m, 209m, 291m, 291m, 291m, 291m, 291m, 291m, 349m, 349m, 209m, 209m]),
        new(2026, "CA", "Los Angeles", "Los Angeles / Orange / Ventura / Edwards AFB less the city of Santa Monica", 86m, [191m, 191m, 191m, 191m, 191m, 191m, 191m, 191m, 191m, 191m, 191m, 191m]),
        new(2026, "CA", "San Francisco", "San Francisco", 92m, [259m, 259m, 259m, 259m, 259m, 259m, 259m, 259m, 272m, 272m, 272m, 272m]),
        new(2026, "AZ", "Phoenix / Scottsdale", "Maricopa", 86m, [160m, 229m, 229m, 161m, 161m, 113m, 113m, 113m, 160m, 160m, 160m, 160m]),
        new(2026, "CO", "Denver / Aurora", "Denver / Adams / Arapahoe / Jefferson", 92m, [165m, 165m, 165m, 215m, 215m, 215m, 215m, 215m, 215m, 215m, 165m, 165m]),
        new(2026, "OR", "Portland", "Multnomah", 86m, [155m, 155m, 155m, 155m, 155m, 155m, 155m, 155m, 155m, 155m, 155m, 155m]),
        new(2026, "LA", "New Orleans", "Orleans / Jefferson", 80m, [157m, 179m, 179m, 179m, 179m, 133m, 133m, 133m, 157m, 157m, 157m, 157m]),
    ];
}
