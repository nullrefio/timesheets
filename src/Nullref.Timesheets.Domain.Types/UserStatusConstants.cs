namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// Where an account is in its life. Worked out from the account (never stored), so the numeric values only matter on the wire.
/// </summary>
public enum UserStatusConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Invited")]
    [Description("Created and invited; no password has been set yet.")]
    Invited = 1,

    [Display(Name = "Active")]
    [Description("Can sign in.")]
    Active = 2,

    [Display(Name = "Locked")]
    [Description("Too many failed sign-ins; locked for a short while.")]
    Locked = 3,

    [Display(Name = "Deactivated")]
    [Description("Switched off. Everything the account did stays attributed to it.")]
    Deactivated = 4,
}
