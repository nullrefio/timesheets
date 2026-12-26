namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// The kind of work a shift entry records. Stored as its underlying <c>int</c>, so the numeric values are contractual: append new
/// members, never renumber or reuse.
/// </summary>
public enum ShiftTypeConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Regular")]
    [Description("Ordinary worked hours; counted toward overtime.")]
    Regular = 1,

    [Display(Name = "On call")]
    [Description("Standby hours paid at the on-call rate; not counted toward overtime.")]
    OnCall = 2,

    [Display(Name = "Call back")]
    [Description("Hours worked when called in; paid at the call-back rate and not counted toward overtime.")]
    CallBack = 3,

    [Display(Name = "Flat shift")]
    [Description("A shift paid at one flat rate per shift.")]
    FlatShift = 4,

    [Display(Name = "Flat day")]
    [Description("A day paid at one flat rate per day.")]
    FlatDay = 5,
}
