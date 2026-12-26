namespace Nullref.Timesheets.Infrastructure;

/// <summary>
/// Bound from the <c>Hirehub</c> section. Off by default: nothing is sent or fetched until it is enabled and has a token and a base URL.
/// </summary>
public class HirehubSettings
{
    /// <summary>What a HireHub placement is called in <c>assignment.external_source</c>, and what the sender must put in <c>Source</c>.</summary>
    public const string SourceName = "HireHub";

    public bool Enabled { get; set; }

    /// <summary>The host only, e.g. <c>https://integration.hirehub.cc</c>; the paths carry <c>/api/v1</c>.</summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>The integration client's token (<c>hh_...</c>). Set it as <c>Hirehub__ApiToken</c>; never commit a value.</summary>
    public string ApiToken { get; set; } = string.Empty;

    /// <summary>
    /// How far back each poll looks. The poll keeps no cursor (applying a change twice is harmless), so this only has to be longer than
    /// the longest outage you want to heal by itself.
    /// </summary>
    public int LookbackHours { get; set; } = 48;

    public bool IsConfigured => Enabled && !string.IsNullOrWhiteSpace(ApiToken) && Uri.TryCreate(BaseUrl, UriKind.Absolute, out _);
}
