namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// The kind of rate a rate line holds, and the kind of calculated line the engine writes. Stored as its underlying <c>int</c>, so the numeric values are contractual: append new
/// members, never renumber or reuse.
/// </summary>
public enum RateTypeConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Regular")]
    [Description("Ordinary hourly rate.")]
    Regular = 1,

    [Display(Name = "Overtime")]
    [Description("Overtime hourly rate (typically 1.5 x regular).")]
    Overtime = 2,

    [Display(Name = "Double time")]
    [Description("Double-time hourly rate (typically 2 x regular); produced by the California daily rule.")]
    DoubleTime = 3,

    [Display(Name = "Holiday")]
    [Description("Hourly rate for hours worked on a facility holiday.")]
    Holiday = 4,

    [Display(Name = "On call")]
    [Description("Hourly standby rate.")]
    OnCall = 5,

    [Display(Name = "Call back")]
    [Description("Hourly call-back rate.")]
    CallBack = 6,

    [Display(Name = "Flat shift")]
    [Description("Flat amount per shift.")]
    FlatShift = 7,

    [Display(Name = "Flat day")]
    [Description("Flat amount per day.")]
    FlatDay = 8,

    [Display(Name = "Meals stipend")]
    [Description("Tax-free meals allowance, paid per worked day or per week.")]
    MealsStipend = 9,

    [Display(Name = "Housing stipend")]
    [Description("Tax-free housing allowance, paid per worked day or per week.")]
    HousingStipend = 10,

    [Display(Name = "Per diem")]
    [Description("Combined tax-free lodging and meals allowance, paid per worked day or per week.")]
    PerDiem = 11,
}
