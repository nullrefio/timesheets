namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// What a caller may do (standards.md §21). Enforced at the controller with
/// <c>[HasPermission]</c> and again, for ownership and facility scope, in the service. Adding one
/// takes an enum value here and a category case in <see cref="PermissionCategoryExtensions"/>.
/// Stored nowhere - roles map to permissions in code - so the values are contractual only to the
/// extent a client switches on the name.
/// </summary>
public enum PermissionConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "View users")]
    UserView = 1,

    [Display(Name = "Manage users")]
    UserManage = 2,

    [Display(Name = "View facilities")]
    FacilityView = 3,

    [Display(Name = "Manage facilities")]
    FacilityManage = 4,

    [Display(Name = "View clinicians")]
    ClinicianView = 5,

    [Display(Name = "Manage clinicians")]
    ClinicianManage = 6,

    [Display(Name = "View assignments")]
    AssignmentView = 7,

    [Display(Name = "Manage assignments")]
    AssignmentManage = 8,

    [Display(Name = "View pay rates")]
    PayRateView = 9,

    [Display(Name = "View bill rates")]
    BillRateView = 10,

    [Display(Name = "Manage rate cards")]
    RateCardManage = 11,

    [Display(Name = "View all timesheets")]
    TimesheetView = 12,

    [Display(Name = "Record own time")]
    TimesheetRecord = 13,

    [Display(Name = "Approve timesheets")]
    TimesheetApprove = 14,

    [Display(Name = "View invoices")]
    InvoiceView = 15,

    [Display(Name = "Manage invoices")]
    InvoiceManage = 16,

    [Display(Name = "View payroll")]
    PayrollView = 17,

    [Display(Name = "Manage payroll")]
    PayrollManage = 18,

    [Display(Name = "Override credential gate")]
    CredentialOverride = 19,

    [Display(Name = "View the audit trail")]
    AuditView = 20,

    [Display(Name = "View the facility portal")]
    FacilityPortalView = 21,
}

public enum PermissionCategoryConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Accounts")]
    Accounts = 1,

    [Display(Name = "Facilities and clinicians")]
    People = 2,

    [Display(Name = "Assignments and rates")]
    Assignments = 3,

    [Display(Name = "Time")]
    Time = 4,

    [Display(Name = "Money")]
    Money = 5,
}

public static class PermissionCategoryExtensions
{
    /// <summary>The category a permission is grouped under. A new permission needs a case here.</summary>
    public static PermissionCategoryConstants GetCategoryForPermission(this PermissionConstants permission)
        => permission switch
        {
            PermissionConstants.UserView or PermissionConstants.UserManage or PermissionConstants.AuditView => PermissionCategoryConstants.Accounts,
            PermissionConstants.FacilityView or PermissionConstants.FacilityManage or PermissionConstants.FacilityPortalView
                or PermissionConstants.ClinicianView or PermissionConstants.ClinicianManage => PermissionCategoryConstants.People,
            PermissionConstants.AssignmentView or PermissionConstants.AssignmentManage
                or PermissionConstants.PayRateView or PermissionConstants.BillRateView
                or PermissionConstants.RateCardManage => PermissionCategoryConstants.Assignments,
            PermissionConstants.TimesheetView or PermissionConstants.TimesheetRecord
                or PermissionConstants.TimesheetApprove or PermissionConstants.CredentialOverride => PermissionCategoryConstants.Time,
            PermissionConstants.InvoiceView or PermissionConstants.InvoiceManage
                or PermissionConstants.PayrollView or PermissionConstants.PayrollManage => PermissionCategoryConstants.Money,
            _ => PermissionCategoryConstants.Unknown,
        };
}
