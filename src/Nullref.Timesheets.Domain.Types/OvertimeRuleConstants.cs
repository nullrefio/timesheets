namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// How an assignment turns worked hours into regular, overtime and double-time hours. Stored as its underlying <c>int</c>, so the numeric values are contractual: append new
/// members, never renumber or reuse.
/// </summary>
public enum OvertimeRuleConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "None")]
    [Description("No overtime; every regular hour is paid at the regular rate.")]
    None = 1,

    [Display(Name = "Weekly40")]
    [Description("Federal rule, and the default for states without a daily overtime rule: hours over 40 in the timesheet week are overtime.")]
    Weekly40 = 2,

    [Display(Name = "CaliforniaDaily")]
    [Description("California: over 8 and over 12 hours in a day, the seventh consecutive day, and over 40 regular hours in the week.")]
    CaliforniaDaily = 3,

    [Display(Name = "AlaskaDaily")]
    [Description("Alaska: over 8 hours in a day and over 40 regular hours in the week.")]
    AlaskaDaily = 4,

    [Display(Name = "ColoradoDaily")]
    [Description("Colorado: over 12 hours in a day, over 12 consecutive hours, and over 40 regular hours in the week.")]
    ColoradoDaily = 5,

    [Display(Name = "NevadaDaily")]
    [Description("Nevada: over 8 hours in a day when the regular rate is under 1.5 times the Nevada minimum wage; otherwise only over 40 hours in the week.")]
    NevadaDaily = 6,

    [Display(Name = "EightEighty")]
    [Description("Hospital 8/80 (FLSA 7(j)): over 8 hours in a day and over 80 regular hours in a 14-day period. Needs the assignment's period start date.")]
    EightEighty = 7,
}
