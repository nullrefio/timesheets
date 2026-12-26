namespace Nullref.Timesheets.Infrastructure;

/// <summary>
/// Which <see cref="PermissionConstants"/> each <see cref="UserRoleConstants"/> holds. Roles and
/// permissions are resolved here from the role on the <c>app_user</c> row, not carried in the
/// bearer token (standards.md §21), so changing this table takes effect on the next request.
/// </summary>
/// <remarks>
/// Rate visibility is deliberately split: a clinician never holds <see cref="PermissionConstants.BillRateView"/>
/// and a facility approver never holds <see cref="PermissionConstants.PayRateView"/>. The service
/// layer also enforces ownership and facility scope on top of these (a permission says what kind of
/// thing, the service says which one).
/// </remarks>
public static class RolePermissions
{
    private static readonly PermissionConstants[] s_all = Enum.GetValues<PermissionConstants>()
        .Where(x => x != PermissionConstants.Unknown)
        .ToArray();

    private static readonly IReadOnlyDictionary<UserRoleConstants, PermissionConstants[]> s_byRole =
        new Dictionary<UserRoleConstants, PermissionConstants[]>
        {
            [UserRoleConstants.Admin] = s_all,
            [UserRoleConstants.Billing] =
            [
                PermissionConstants.FacilityView, PermissionConstants.ClinicianView, PermissionConstants.AssignmentView,
                PermissionConstants.PayRateView, PermissionConstants.BillRateView, PermissionConstants.TimesheetView,
                PermissionConstants.InvoiceView, PermissionConstants.InvoiceManage, PermissionConstants.AuditView,
            ],
            [UserRoleConstants.Payroll] =
            [
                PermissionConstants.FacilityView, PermissionConstants.ClinicianView, PermissionConstants.AssignmentView,
                PermissionConstants.PayRateView, PermissionConstants.TimesheetView,
                PermissionConstants.PayrollView, PermissionConstants.PayrollManage,
            ],
            [UserRoleConstants.AccountManager] =
            [
                PermissionConstants.FacilityView, PermissionConstants.FacilityManage,
                PermissionConstants.ClinicianView, PermissionConstants.ClinicianManage,
                PermissionConstants.AssignmentView, PermissionConstants.AssignmentManage,
                PermissionConstants.PayRateView, PermissionConstants.BillRateView, PermissionConstants.RateCardManage,
                PermissionConstants.TimesheetView, PermissionConstants.TimesheetApprove, PermissionConstants.CredentialOverride,
                PermissionConstants.InvoiceView, PermissionConstants.PayrollView,
            ],
            [UserRoleConstants.Viewer] =
            [
                PermissionConstants.FacilityView, PermissionConstants.ClinicianView, PermissionConstants.AssignmentView,
                PermissionConstants.PayRateView, PermissionConstants.BillRateView, PermissionConstants.TimesheetView,
                PermissionConstants.InvoiceView, PermissionConstants.PayrollView, PermissionConstants.AuditView,
            ],
            [UserRoleConstants.Clinician] =
            [
                PermissionConstants.AssignmentView, PermissionConstants.PayRateView, PermissionConstants.TimesheetRecord,
            ],
            [UserRoleConstants.Approver] =
            [
                PermissionConstants.AssignmentView, PermissionConstants.BillRateView, PermissionConstants.TimesheetApprove,
                PermissionConstants.InvoiceView, PermissionConstants.FacilityPortalView,
            ],
        };

    public static IReadOnlyCollection<PermissionConstants> For(UserRoleConstants role)
        => s_byRole.TryGetValue(role, out var permissions) ? permissions : [];

    public static bool Has(UserRoleConstants role, PermissionConstants permission)
        => For(role).Contains(permission);

    /// <summary>Agency staff (everything except clinicians and facility approvers).</summary>
    public static bool IsStaff(UserRoleConstants role)
        => role is UserRoleConstants.Admin or UserRoleConstants.Billing or UserRoleConstants.Payroll
            or UserRoleConstants.AccountManager or UserRoleConstants.Viewer;
}
