import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router-dom'
import type { Permission } from '../lib/api'
import { useAuth } from './auth'
import { Spinner } from '../components/ui'

/**
 * Route guard. Signed out goes to sign-in (and back afterwards); signed in without any of the listed permissions
 * gets a plain explanation instead of a blank page. Server-side checks still apply: this only saves the trip.
 */
export function RequirePermission({ any, children }: { any?: Permission[]; children: ReactNode }) {
  const { user, loading, signedIn, can } = useAuth()
  const location = useLocation()

  if (!signedIn)
    return <Navigate to="/login" replace state={{ from: location.pathname + location.search }} />
  if (loading || !user) return <Spinner label="Checking your access" />
  if (any && !can(...any)) {
    return (
      <section className="stack" role="alert">
        <h1>Not available for your role</h1>
        <p>
          Your account ({user.role}) cannot open this page. Ask an administrator if you think it
          should.
        </p>
      </section>
    )
  }
  return <>{children}</>
}
