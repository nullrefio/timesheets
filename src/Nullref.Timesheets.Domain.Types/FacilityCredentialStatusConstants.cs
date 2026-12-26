namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// How a clinician on assignment stands against the credentials the placement requires, as a facility sees it (no documents, just the standing).
/// Stored nowhere; the numeric values are contractual for the API, so append new members, never renumber.
/// </summary>
public enum FacilityCredentialStatusConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Valid")]
    [Description("Every required credential is on file and valid beyond the next 30 days.")]
    Valid = 1,

    [Display(Name = "Expiring")]
    [Description("Every required credential is valid today, and one expires within 30 days.")]
    Expiring = 2,

    [Display(Name = "Needs attention")]
    [Description("A required credential is missing or has expired.")]
    Attention = 3,
}
