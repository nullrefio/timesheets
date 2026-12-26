import { useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { Link, Navigate, useLocation, useNavigate, useSearchParams } from 'react-router-dom'
import { useAuth } from '../auth/auth'
import { ApiError } from '../lib/api'
import { useRequestSignInLink } from '../lib/queries'
import { Button, Card, ErrorState, Field } from '../components/ui'

/** Seeded by MockData (one shared password), so a demo starts with a click. Demonstration data only. */
const DEMO_PASSWORD = 'Demo-pass-2026'
const DEMO_ACCOUNTS: { label: string; email: string }[] = [
  { label: 'Admin', email: 'admin@example.test' },
  { label: 'Billing', email: 'billing@example.test' },
  { label: 'Payroll', email: 'payroll@example.test' },
  { label: 'Account manager', email: 'accountmanager1@example.test' },
  { label: 'Facility approver', email: 'approver1@example.test' },
]

export default function Login() {
  const { signIn, signedIn } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const [params] = useSearchParams()
  const demoInbox = params.get('demo') === 'inbox'
  const from =
    (location.state as { from?: string } | null)?.from ??
    (demoInbox ? '/messages?open=approval' : '/')
  const [email, setEmail] = useState(DEMO_ACCOUNTS[0].email)
  const [password, setPassword] = useState(DEMO_PASSWORD)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const link = useRequestSignInLink()
  // `/login?demo=inbox` (the public site's "See the inbox") signs in as a demo facility approver and opens the newest approval email.
  const demoStarted = useRef(false)
  useEffect(() => {
    if (!demoInbox || signedIn || demoStarted.current) return
    demoStarted.current = true
    const approver = DEMO_ACCOUNTS.find((a) => a.label === 'Facility approver')!
    setBusy(true)
    signIn(approver.email, DEMO_PASSWORD)
      .catch((e: unknown) => {
        setEmail(approver.email)
        setError(e instanceof ApiError ? e.message : 'Could not reach the server. Try again.')
      })
      .finally(() => setBusy(false))
  }, [demoInbox, signedIn, signIn])

  if (signedIn) return <Navigate to={from} replace />

  async function submit(event: FormEvent) {
    event.preventDefault()
    setBusy(true)
    setError(null)
    try {
      await signIn(email.trim(), password)
      navigate(from, { replace: true })
    } catch (e) {
      setError(e instanceof ApiError ? e.message : 'Could not reach the server. Try again.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="stack narrow login">
      <h1>Sign in</h1>
      <Card>
        <form className="stack" onSubmit={submit}>
          <Field label="Email">
            {(id) => (
              <input
                id={id}
                type="email"
                autoComplete="username"
                required
                value={email}
                onChange={(e) => setEmail(e.target.value)}
              />
            )}
          </Field>
          <Field label="Password">
            {(id) => (
              <input
                id={id}
                type="password"
                autoComplete="current-password"
                required
                value={password}
                onChange={(e) => setPassword(e.target.value)}
              />
            )}
          </Field>
          {error && (
            <p role="alert" className="state state-error">
              {error}
            </p>
          )}
          <Button type="submit" variant="primary" className="btn-sm" busy={busy}>
            Sign in
          </Button>
          <div className="row">
            <Link to="/forgot-password">Forgot password?</Link>
            <Button
              variant="quiet"
              className="btn-sm"
              busy={link.isPending}
              disabled={email.trim() === ''}
              onClick={() => link.mutate(email.trim())}
            >
              Email me a sign-in link
            </Button>
          </div>
          {link.isSuccess && (
            <p role="status" className="state">
              If {email.trim()} belongs to a clinician or facility approver, a one-time sign-in link
              is on its way. It works for 15 minutes.
            </p>
          )}
          {link.isError && <ErrorState error={link.error} />}
          <div className="stack" role="group" aria-label="Demo accounts">
            <p className="muted">
              Demo: the form is filled in with a demonstration user. Switch to another role to see
              its pages.
            </p>
            <div className="row">
              {DEMO_ACCOUNTS.map((a) => (
                <Button
                  key={a.email}
                  variant="quiet"
                  className="btn-sm"
                  aria-pressed={email === a.email}
                  onClick={() => {
                    setEmail(a.email)
                    setPassword(DEMO_PASSWORD)
                  }}
                >
                  {a.label}
                </Button>
              ))}
            </div>
          </div>
        </form>
      </Card>
    </div>
  )
}
