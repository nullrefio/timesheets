import { Navigate } from 'react-router-dom'
import { useAuth } from '../auth/auth'
import { Spinner } from '../components/ui'
import Landing from './Landing'
import Overview from './Overview'

/** Shows the public overview when signed out; shows the overview to admins and account managers and sends every other role to its own start page. */
export default function Home() {
  const { user, loading, signedIn, can } = useAuth()
  if (!signedIn) return <Landing />
  if (loading || !user) return <Spinner label="Loading your account" />
  if (user.role === 'Admin' || user.role === 'AccountManager') return <Overview />
  if (can('TimesheetRecord')) return <Navigate to="/week" replace />
  if (can('FacilityPortalView')) return <Navigate to="/facility" replace />
  if (can('TimesheetApprove')) return <Navigate to="/approvals" replace />
  if (can('InvoiceView')) return <Navigate to="/invoices" replace />
  if (can('PayrollView')) return <Navigate to="/payroll" replace />
  if (can('TimesheetView')) return <Navigate to="/timesheets" replace />
  return <p>Your role has no pages yet.</p>
}
