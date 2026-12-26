import type { Permission } from '../lib/api'

export interface NavLinkDef {
  to: string
  label: string
  /** Shown when the role holds any of these. Omitted: shown to every signed-in user. */
  any?: Permission[]
  /** Only shown to these roles (in addition to `any`). */
  roles?: string[]
  /** Only shown when the account is linked to an active clinician (the API refuses everyone else). */
  clinician?: boolean
  /** Match the path exactly, so `/` is not active on every page. */
  end?: boolean
  /** Show the number of submitted timesheets beside the label. */
  countSubmitted?: boolean
  /** Show the number of unread messages beside the label. */
  countUnread?: boolean
}

export interface NavGroup {
  /** Heading for the group; omitted for the first, unlabelled group. */
  label?: string
  links: NavLinkDef[]
}

/** The signed-in navigation. Permission filtering lives in the Sidebar (the API stays the authority). */
export const NAV_GROUPS: NavGroup[] = [
  {
    links: [
      {
        to: '/',
        label: 'Overview',
        any: ['TimesheetView'],
        roles: ['Admin', 'AccountManager'],
        end: true,
      },
      { to: '/week', label: 'My week', any: ['TimesheetRecord'], clinician: true },
      { to: '/earnings', label: 'My earnings', any: ['TimesheetRecord'], clinician: true },
      { to: '/facility', label: 'Facility home', any: ['FacilityPortalView'] },
      { to: '/timesheets', label: 'Timesheets', any: ['TimesheetView'] },
      { to: '/approvals', label: 'Approvals', any: ['TimesheetApprove'], countSubmitted: true },
      { to: '/assignments', label: 'Assignments', any: ['AssignmentView'] },
      { to: '/credentials', label: 'Credentials', any: ['ClinicianView', 'TimesheetRecord'] },
    ],
  },
  {
    label: 'Money',
    links: [
      { to: '/invoices', label: 'Invoices', any: ['InvoiceView'] },
      { to: '/payroll', label: 'Payroll', any: ['PayrollView'] },
      { to: '/pay-rules', label: 'Pay rules' },
      { to: '/settings/payroll', label: 'Payroll settings', any: ['PayrollView'] },
      { to: '/settings/billing', label: 'Billing contacts', any: ['InvoiceView'] },
      {
        to: '/settings/expense-rules',
        label: 'Expense rules',
        any: ['RateCardManage', 'FacilityManage'],
      },
    ],
  },
  {
    label: 'Account',
    links: [
      { to: '/messages', label: 'Messages', countUnread: true },
      {
        to: '/settings/credentials',
        label: 'Credential rules',
        any: ['ClinicianManage', 'FacilityManage'],
      },
      { to: '/settings/approvals', label: 'Approval settings', any: ['FacilityManage'] },
      { to: '/settings/notifications', label: 'Notifications' },
      { to: '/settings/profile', label: 'Profile' },
      { to: '/settings/users', label: 'Users', any: ['UserView'] },
      { to: '/audit', label: 'Audit trail', any: ['AuditView'] },
    ],
  },
]
