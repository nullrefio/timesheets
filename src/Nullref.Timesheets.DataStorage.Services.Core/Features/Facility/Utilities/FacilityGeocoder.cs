namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Utilities;

/// <summary>A position in degrees.</summary>
public sealed record GeocodedPoint(double Latitude, double Longitude);

/// <summary>
/// Turns a US ZIP code into a position. Implemented by an integration project (the geolocation API client) and registered only when that
/// integration is configured; with none registered, facility coordinates are the ones an administrator types in.
/// </summary>
public interface IZipCoordinateLookup
{
    /// <summary>The centre of the ZIP code, or null when it is unknown or the lookup is unavailable. Never throws.</summary>
    Task<GeocodedPoint?> Find(string zipCode);
}

/// <summary>Fills in a facility's coordinates when it has none and a lookup can supply them.</summary>
public interface IFacilityGeocoder
{
    /// <summary>Sets <c>Latitude</c> and <c>Longitude</c> from the postal code when both are empty. Returns true when it set them.</summary>
    Task<bool> Fill(DbEntity.Facility facility);
}

[ScopedLifetime]
public class FacilityGeocoder : IFacilityGeocoder
{
    private readonly IReadOnlyList<IZipCoordinateLookup> _lookups;

    public FacilityGeocoder(IEnumerable<IZipCoordinateLookup> lookups)
    {
        _lookups = lookups.ToList();
    }

    public async Task<bool> Fill(DbEntity.Facility facility)
    {
        if (facility.Latitude is not null || facility.Longitude is not null || _lookups.Count == 0)
            return false;

        var zip = ZipOf(facility.PostalCode);
        if (zip is null)
            return false;

        foreach (var lookup in _lookups)
        {
            var point = await lookup.Find(zip);
            if (point is null)
                continue;

            facility.Latitude = (decimal)Math.Round(point.Latitude, 6);
            facility.Longitude = (decimal)Math.Round(point.Longitude, 6);
            return true;
        }

        return false;
    }

    /// <summary>The five-digit ZIP at the start of a postal code (ZIP+4 is cut), or null.</summary>
    public static string? ZipOf(string? postalCode)
    {
        var text = postalCode?.Trim();
        if (text is null || text.Length < 5 || !text.Take(5).All(char.IsAsciiDigit))
            return null;

        return text[..5];
    }
}
