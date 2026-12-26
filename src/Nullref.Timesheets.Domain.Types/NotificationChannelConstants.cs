namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// How a message reaches its recipient. Stored as its underlying <c>int</c>, so the numeric values are contractual: append new
/// members, never renumber or reuse.
/// </summary>
public enum NotificationChannelConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Email")]
    [Description("An email with an HTML body and a plain-text alternative.")]
    Email = 1,

    [Display(Name = "Sms")]
    [Description("A text message of at most 160 characters.")]
    Sms = 2,
}
