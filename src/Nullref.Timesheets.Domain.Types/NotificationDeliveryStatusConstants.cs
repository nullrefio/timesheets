namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// Where a stored message is on its way out. Stored as its underlying <c>int</c>, so the numeric values are contractual: append new
/// members, never renumber or reuse.
/// </summary>
public enum NotificationDeliveryStatusConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Pending")]
    [Description("Waiting for the dispatch job to hand it to the provider.")]
    Pending = 1,

    [Display(Name = "Sent")]
    [Description("Accepted by the email or text provider.")]
    Sent = 2,

    [Display(Name = "Stored")]
    [Description("Kept in the in-app inbox only: capture mode, a suppressed domain, or no provider configured.")]
    Stored = 3,

    [Display(Name = "Failed")]
    [Description("The provider refused it or every attempt failed.")]
    Failed = 4,
}
