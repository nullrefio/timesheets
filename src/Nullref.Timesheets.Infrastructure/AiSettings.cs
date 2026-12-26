namespace Nullref.Timesheets.Infrastructure;

/// <summary>
/// Bound from the <c>Ai</c> section: the model that reads a facility's paper timesheet. Without a key nothing is sent anywhere; the scan is
/// stored and the clinician types the hours beside it.
/// </summary>
public class AiSettings
{
    public const string DefaultModel = "claude-sonnet-5-5";
    public const string DefaultBaseUrl = "https://api.anthropic.com";

    /// <summary>Set it as <c>Ai__ApiKey</c>; never commit a value.</summary>
    public string ApiKey { get; set; } = string.Empty;

    public string Model { get; set; } = DefaultModel;

    public string BaseUrl { get; set; } = DefaultBaseUrl;

    /// <summary>How long one reading may take before it is given up (the scan is still stored).</summary>
    public int TimeoutSeconds { get; set; } = 60;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey) && Uri.TryCreate(BaseUrl, UriKind.Absolute, out _);
}
