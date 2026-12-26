namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// Whose mileage rate a <c>mileage_rate</c> row is. Stored as its underlying <c>int</c>; the values are contractual.
/// </summary>
public enum MileageRateScopeConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Default")]
    [Description("The rate used for both pay and billing when nothing more specific applies (the IRS business rate).")]
    Default = 1,

    [Display(Name = "Facility")]
    [Description("What a facility is billed per mile; overrides the default for billing.")]
    Facility = 2,

    [Display(Name = "Assignment")]
    [Description("What the clinician is paid per mile on one assignment; overrides the default for pay.")]
    Assignment = 3,
}
