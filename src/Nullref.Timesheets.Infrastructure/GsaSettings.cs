namespace Nullref.Timesheets.Infrastructure;

/// <summary>
/// Bound from the <c>Gsa</c> section: the GSA Per Diem API that keeps the federal lodging and meals maximums current. Without a key nothing is fetched and the
/// built-in snapshot (plus any rows already in <c>gsa_per_diem</c>) answers.
/// </summary>
public class GsaSettings
{
    public const string DefaultBaseUrl = "https://api.gsa.gov/travel/perdiem/v2";

    /// <summary>An api.data.gov key, set as <c>Gsa__ApiKey</c>; never commit a value.</summary>
    public string ApiKey { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = DefaultBaseUrl;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey) && Uri.TryCreate(BaseUrl, UriKind.Absolute, out _);
}
