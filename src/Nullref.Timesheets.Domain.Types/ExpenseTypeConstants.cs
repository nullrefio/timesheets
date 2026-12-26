namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// The kind of expense a clinician records. Stored as its underlying <c>int</c>, so the numeric values are contractual: append new
/// members, never renumber or reuse.
/// </summary>
public enum ExpenseTypeConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Mileage")]
    [Description("Miles driven.")]
    Mileage = 1,

    [Display(Name = "Travel")]
    [Description("Airfare, rail, rental car and other travel.")]
    Travel = 2,

    [Display(Name = "Lodging")]
    [Description("Hotel or housing.")]
    Lodging = 3,

    [Display(Name = "Meals")]
    [Description("Meals and per-diem food.")]
    Meals = 4,

    [Display(Name = "Other")]
    [Description("Anything else the facility agreed to reimburse.")]
    Other = 5,
}
