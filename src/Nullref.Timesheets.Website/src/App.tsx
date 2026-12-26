import { Suspense, lazy } from 'react'
import { Route, Routes } from 'react-router-dom'
import { Layout } from './components/Layout'
import { Spinner } from './components/ui'
import { RequirePermission } from './auth/RequirePermission'

const Home = lazy(() => import('./pages/Home'))
const Login = lazy(() => import('./pages/Login'))
const MyWeek = lazy(() => import('./pages/MyWeek'))
const Earnings = lazy(() => import('./pages/Earnings'))
const FacilityPortal = lazy(() => import('./pages/FacilityPortal'))
const Approvals = lazy(() => import('./pages/Approvals'))
const Board = lazy(() => import('./pages/Board'))
const TimesheetPage = lazy(() => import('./pages/TimesheetPage'))
const ApproveByLink = lazy(() => import('./pages/ApproveByLink'))
const Assignments = lazy(() => import('./pages/Assignments'))
const InvoiceList = lazy(() => import('./pages/Invoices').then((m) => ({ default: m.InvoiceList })))
const InvoiceDetail = lazy(() =>
  import('./pages/Invoices').then((m) => ({ default: m.InvoiceDetail })),
)
const PayrollList = lazy(() => import('./pages/Payroll').then((m) => ({ default: m.PayrollList })))
const PayrollDetail = lazy(() =>
  import('./pages/Payroll').then((m) => ({ default: m.PayrollDetail })),
)
const Messages = lazy(() => import('./pages/Messages'))
const NotificationSettings = lazy(() => import('./pages/NotificationSettings'))
const Users = lazy(() => import('./pages/Users'))
const Profile = lazy(() => import('./pages/Profile'))
const ApprovalSettings = lazy(() => import('./pages/ApprovalSettings'))
const PayrollSettings = lazy(() => import('./pages/PayrollSettings'))
const BillingSettings = lazy(() => import('./pages/BillingSettings'))
const ExpenseRules = lazy(() => import('./pages/ExpenseRules'))
const Credentials = lazy(() => import('./pages/Credentials'))
const Audit = lazy(() => import('./pages/Audit'))
const CredentialSettings = lazy(() => import('./pages/CredentialSettings'))
const AccountLinks = (name: 'ForgotPassword' | 'ResetPassword' | 'AcceptInvite' | 'SignInLink') =>
  lazy(() => import('./pages/AccountLinks').then((m) => ({ default: m[name] })))
const ForgotPassword = AccountLinks('ForgotPassword')
const ResetPassword = AccountLinks('ResetPassword')
const AcceptInvite = AccountLinks('AcceptInvite')
const SignInLink = AccountLinks('SignInLink')
const Landing = lazy(() => import('./pages/Landing'))
const HowItWorks = lazy(() => import('./pages/HowItWorks'))
const WhatItDoes = lazy(() => import('./pages/WhatItDoes'))
const WhyYouNeedIt = lazy(() => import('./pages/WhyYouNeedIt'))
const PayRules = lazy(() => import('./pages/PayRules'))
const Demo = lazy(() => import('./pages/Demo'))
const NotFound = lazy(() => import('./pages/NotFound'))

export default function App() {
  return (
    <Suspense fallback={<Spinner />}>
      <Routes>
        <Route element={<Layout />}>
          <Route path="/" element={<Home />} />
          <Route path="/login" element={<Login />} />
          <Route path="/forgot-password" element={<ForgotPassword />} />
          <Route path="/reset-password/:token" element={<ResetPassword />} />
          <Route path="/r/:token" element={<ResetPassword />} />
          <Route path="/invite/:token" element={<AcceptInvite />} />
          <Route path="/i/:token" element={<AcceptInvite />} />
          <Route path="/sign-in-link/:token" element={<SignInLink />} />
          <Route path="/s/:token" element={<SignInLink />} />
          <Route path="/about" element={<Landing />} />
          <Route path="/how-it-works" element={<HowItWorks />} />
          <Route path="/what-it-does" element={<WhatItDoes />} />
          <Route path="/why" element={<WhyYouNeedIt />} />
          <Route path="/pay-rules" element={<PayRules />} />
          <Route path="/demo" element={<Demo />} />
          <Route path="/approve/:token" element={<ApproveByLink />} />
          <Route path="/a/:token" element={<ApproveByLink />} />
          <Route
            path="/week"
            element={
              <RequirePermission any={['TimesheetRecord']}>
                <MyWeek />
              </RequirePermission>
            }
          />
          <Route
            path="/earnings"
            element={
              <RequirePermission any={['TimesheetRecord']}>
                <Earnings />
              </RequirePermission>
            }
          />
          <Route
            path="/facility"
            element={
              <RequirePermission any={['FacilityPortalView']}>
                <FacilityPortal />
              </RequirePermission>
            }
          />
          <Route
            path="/approvals"
            element={
              <RequirePermission any={['TimesheetApprove']}>
                <Approvals />
              </RequirePermission>
            }
          />
          <Route
            path="/timesheets"
            element={
              <RequirePermission any={['TimesheetView']}>
                <Board />
              </RequirePermission>
            }
          />
          <Route
            path="/timesheets/:id"
            element={
              <RequirePermission any={['TimesheetView', 'TimesheetRecord', 'TimesheetApprove']}>
                <TimesheetPage />
              </RequirePermission>
            }
          />
          <Route
            path="/assignments"
            element={
              <RequirePermission any={['AssignmentView']}>
                <Assignments />
              </RequirePermission>
            }
          />
          <Route
            path="/invoices"
            element={
              <RequirePermission any={['InvoiceView']}>
                <InvoiceList />
              </RequirePermission>
            }
          />
          <Route
            path="/invoices/:id"
            element={
              <RequirePermission any={['InvoiceView']}>
                <InvoiceDetail />
              </RequirePermission>
            }
          />
          <Route
            path="/payroll"
            element={
              <RequirePermission any={['PayrollView']}>
                <PayrollList />
              </RequirePermission>
            }
          />
          <Route
            path="/payroll/:id"
            element={
              <RequirePermission any={['PayrollView']}>
                <PayrollDetail />
              </RequirePermission>
            }
          />
          <Route
            path="/messages"
            element={
              <RequirePermission>
                <Messages />
              </RequirePermission>
            }
          />
          <Route
            path="/settings/notifications"
            element={
              <RequirePermission>
                <NotificationSettings />
              </RequirePermission>
            }
          />
          <Route
            path="/settings/users"
            element={
              <RequirePermission any={['UserView']}>
                <Users />
              </RequirePermission>
            }
          />
          <Route
            path="/settings/profile"
            element={
              <RequirePermission>
                <Profile />
              </RequirePermission>
            }
          />
          <Route
            path="/settings/expense-rules"
            element={
              <RequirePermission any={['RateCardManage', 'FacilityManage']}>
                <ExpenseRules />
              </RequirePermission>
            }
          />
          <Route
            path="/credentials"
            element={
              <RequirePermission any={['ClinicianView', 'TimesheetRecord']}>
                <Credentials />
              </RequirePermission>
            }
          />
          <Route
            path="/settings/credentials"
            element={
              <RequirePermission any={['ClinicianManage', 'FacilityManage']}>
                <CredentialSettings />
              </RequirePermission>
            }
          />
          <Route
            path="/settings/approvals"
            element={
              <RequirePermission any={['FacilityManage']}>
                <ApprovalSettings />
              </RequirePermission>
            }
          />
          <Route
            path="/settings/payroll"
            element={
              <RequirePermission any={['PayrollView']}>
                <PayrollSettings />
              </RequirePermission>
            }
          />
          <Route
            path="/settings/billing"
            element={
              <RequirePermission any={['InvoiceView']}>
                <BillingSettings />
              </RequirePermission>
            }
          />
          <Route
            path="/audit"
            element={
              <RequirePermission any={['AuditView']}>
                <Audit />
              </RequirePermission>
            }
          />
          <Route path="*" element={<NotFound />} />
        </Route>
      </Routes>
    </Suspense>
  )
}
