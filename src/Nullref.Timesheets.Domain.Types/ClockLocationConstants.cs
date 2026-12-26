namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// Where a punch was made relative to the facility's geofence. Stored as its underlying <c>int</c>; the values are contractual.
/// </summary>
public enum ClockLocationConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Inside the fence")]
    [Description("The device reported a position within the facility's geofence.")]
    Inside = 1,

    [Display(Name = "Outside the fence")]
    [Description("The device reported a position beyond the facility's geofence. The punch is kept and flagged.")]
    Outside = 2,

    [Display(Name = "Location not shared")]
    [Description("The clinician did not allow the browser to share a position.")]
    NotShared = 3,

    [Display(Name = "No geofence")]
    [Description("The facility has no coordinates, so the position could not be compared.")]
    NoGeofence = 4,
}
