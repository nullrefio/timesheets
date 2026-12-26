namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// The role on an <c>app_user</c>. A role maps to a fixed set of <see cref="PermissionConstants"/>
/// (see <c>RolePermissions</c> in Infrastructure). Stored as its underlying <c>int</c>; the values
/// are contractual.
/// </summary>
public enum UserRoleConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Admin")]
    [Description("Agency administrator: everything, including accounts.")]
    Admin = 1,

    [Display(Name = "Billing")]
    [Description("Agency staff who build and issue invoices.")]
    Billing = 2,

    [Display(Name = "Payroll")]
    [Description("Agency staff who build and export payroll batches.")]
    Payroll = 3,

    [Display(Name = "Account manager")]
    [Description("Agency staff who manage facilities, assignments and rate cards.")]
    AccountManager = 4,

    [Display(Name = "Viewer")]
    [Description("Agency staff with read-only access, including rates.")]
    Viewer = 5,

    [Display(Name = "Clinician")]
    [Description("Records their own shifts and expenses; never sees bill rates.")]
    Clinician = 6,

    [Display(Name = "Approver")]
    [Description("Facility manager who approves timesheets for their facility; never sees pay rates.")]
    Approver = 7,
}
