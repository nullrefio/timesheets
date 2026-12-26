namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// A day of the week, ISO numbered (Monday = 1 ... Sunday = 7) so it maps straight onto NodaTime's
/// <c>IsoDayOfWeek</c>. Used for a facility's configurable timesheet week start. Stored as its
/// underlying <c>int</c>; the values are contractual.
/// </summary>
public enum DayOfWeekConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Monday")]
    Monday = 1,

    [Display(Name = "Tuesday")]
    Tuesday = 2,

    [Display(Name = "Wednesday")]
    Wednesday = 3,

    [Display(Name = "Thursday")]
    Thursday = 4,

    [Display(Name = "Friday")]
    Friday = 5,

    [Display(Name = "Saturday")]
    Saturday = 6,

    [Display(Name = "Sunday")]
    Sunday = 7,
}
