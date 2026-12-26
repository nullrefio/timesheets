using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.GsaPerDiem.Utilities;

/// <summary>One place's rates: lodging for each calendar month (index 0 is January) and the daily M&amp;IE.</summary>
public sealed record GsaRates(int FiscalYear, string State, string Locality, string? Counties, decimal MealsAndIncidentals, IReadOnlyList<decimal> LodgingByMonth)
{
    public bool IsStandard => State.Length == 0;

    public decimal LodgingFor(int month) => LodgingByMonth[month - 1];

    public static GsaRates FromEntity(DbEntity.GsaPerDiem x) => new(
        x.FiscalYear, x.State, x.Locality, x.Counties, x.MealsAndIncidentals,
        [x.LodgingJan, x.LodgingFeb, x.LodgingMar, x.LodgingApr, x.LodgingMay, x.LodgingJun, x.LodgingJul, x.LodgingAug, x.LodgingSep, x.LodgingOct, x.LodgingNov, x.LodgingDec]);

    /// <summary>The place names GSA lists in <see cref="Locality"/>, split on "/" and lower-cased.</summary>
    public IEnumerable<string> Names => Locality.Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(Normalise);

    public static string Normalise(string name) => name.Replace(".", "").Replace("'", " ").Replace("-", " ").Trim().ToLowerInvariant();

    /// <summary>The federal fiscal year a date falls in: October to September, named for the year it ends in.</summary>
    public static int FiscalYearOf(LocalDate date) => date.Month >= 10 ? date.Year + 1 : date.Year;
}
