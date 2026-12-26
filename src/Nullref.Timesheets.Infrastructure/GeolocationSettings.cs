namespace Nullref.Timesheets.Infrastructure;

/// <summary>
/// Bound from the <c>Geolocation</c> section: the geolocation API that turns a facility's ZIP code into coordinates for the clock-in geofence.
/// Off by default. While it is off (or a lookup fails) a facility's coordinates are the ones an administrator types in; nothing else changes.
/// </summary>
public class GeolocationSettings
{
    public bool Enabled { get; set; }

    /// <summary>The host of the geolocation API gateway.</summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>Sent as a bearer token. Set it as <c>Geolocation__ApiToken</c>; never commit a value.</summary>
    public string ApiToken { get; set; } = string.Empty;

    public bool IsConfigured => Enabled && Uri.TryCreate(BaseUrl, UriKind.Absolute, out _);
}
