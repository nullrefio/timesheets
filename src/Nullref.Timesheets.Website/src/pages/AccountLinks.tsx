import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { useAuth } from '../auth/auth'
import { ApiError } from '../lib/api'
import type { AccountTokenInfo } from '../lib/api'
import {
  useAcceptInvite,
  useInviteInfo,
  useRedeemSignInLink,
  useRequestPasswordReset,
  useResetInfo,
  useResetPassword,
} from '../lib/queries'
import { PasswordForm } from '../components/PasswordForm'
import { Button, Card, ErrorState, Field, Spinner } from '../components/ui'

const serverMessage = (error: unknown): string | null =>
  error instanceof ApiError
    ? error.message
    : error
      ? 'Could not reach the server. Try again.'
      : null

function DeadLink({ what }: { what: string }) {
  return (
    <section className="stack narrow" role="alert">
      <h1>This link is not valid or has already been used</h1>
      <p>{what}</p>
      <p>
        <Link to="/login">Back to sign in</Link>
      </p>
    </section>
  )
}

/** Asks for a reset link. The answer is the same whether or not the address has an account. */
export function ForgotPassword() {
  const [email, setEmail] = useState('')
  const request = useRequestPasswordReset()

  const submit = (event: FormEvent) => {
    event.preventDefault()
    request.mutate(email.trim())
  }

  return (
    <div className="stack narrow">
      <h1>Forgot your password?</h1>
      {request.isSuccess ? (
        <Card>
          <p role="status">
            If {email.trim()} has an account, a message with a link to choose a new password is on
            its way. The link works for 60 minutes.
          </p>
          <p>
            <Link to="/login">Back to sign in</Link>
          </p>
        </Card>
      ) : (
        <Card>
          <form className="stack" onSubmit={submit}>
            <p>Enter the email address you sign in with and we will send you a link.</p>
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
            {request.isError && <ErrorState error={request.error} />}
            <Button type="submit" variant="primary" busy={request.isPending}>
              Send the link
            </Button>
            <Link to="/login">Back to sign in</Link>
          </form>
        </Card>
      )}
    </div>
  )
}

/** Shared by the reset and invitation pages: who it is for, a password form, and signing in on success. */
function ChoosePassword({
  info,
  heading,
  intro,
  submitLabel,
  busy,
  error,
  onSubmit,
}: {
  info: AccountTokenInfo
  heading: string
  intro: string
  submitLabel: string
  busy: boolean
  error: string | null
  onSubmit: (password: string) => void
}) {
  return (
    <div className="stack narrow">
      <h1>{heading}</h1>
      <Card>
        <p>{intro}</p>
        <p className="muted">{info.email}</p>
        <PasswordForm submitLabel={submitLabel} busy={busy} error={error} onSubmit={onSubmit} />
      </Card>
    </div>
  )
}

/** `/reset-password/:token` (and `/r/:token`, the short form a text carries). */
export function ResetPassword() {
  const { token = '' } = useParams()
  const info = useResetInfo(token)
  const reset = useResetPassword()
  const { adoptToken } = useAuth()
  const navigate = useNavigate()

  if (info.isPending) return <Spinner label="Checking the link" />
  if (info.isError) {
    return info.error instanceof ApiError && info.error.status === 404 ? (
      <DeadLink what="Ask for a new reset link from the sign-in page." />
    ) : (
      <ErrorState error={info.error} retry={() => void info.refetch()} />
    )
  }

  return (
    <ChoosePassword
      info={info.data}
      heading="Choose a new password"
      intro={`Choosing a new password for ${info.data.displayName} signs you out everywhere else.`}
      submitLabel="Save and sign in"
      busy={reset.isPending}
      error={serverMessage(reset.error)}
      onSubmit={(newPassword) =>
        reset.mutate(
          { token, newPassword },
          {
            onSuccess: async (result) => {
              await adoptToken(result.accessToken)
              navigate('/', { replace: true })
            },
          },
        )
      }
    />
  )
}

/** `/invite/:token` (and `/i/:token`): the first password of an invited account. */
export function AcceptInvite() {
  const { token = '' } = useParams()
  const info = useInviteInfo(token)
  const accept = useAcceptInvite()
  const { adoptToken } = useAuth()
  const navigate = useNavigate()

  if (info.isPending) return <Spinner label="Checking the invitation" />
  if (info.isError) {
    return info.error instanceof ApiError && info.error.status === 404 ? (
      <DeadLink what="Ask the person who invited you to send a new invitation." />
    ) : (
      <ErrorState error={info.error} retry={() => void info.refetch()} />
    )
  }

  return (
    <ChoosePassword
      info={info.data}
      heading={`Welcome, ${info.data.displayName}`}
      intro={`Choose a password to finish setting up your ${info.data.role} account.`}
      submitLabel="Create my account and sign in"
      busy={accept.isPending}
      error={serverMessage(accept.error)}
      onSubmit={(password) =>
        accept.mutate(
          { token, password },
          {
            onSuccess: async (result) => {
              await adoptToken(result.accessToken)
              navigate('/', { replace: true })
            },
          },
        )
      }
    />
  )
}

/**
 * `/sign-in-link/:token` (and `/s/:token`). The link only opens this page; signing in is a click, so a mail scanner that
 * fetches the link cannot use it up.
 */
export function SignInLink() {
  const { token = '' } = useParams()
  const redeem = useRedeemSignInLink()
  const { adoptToken } = useAuth()
  const navigate = useNavigate()

  if (redeem.isError && redeem.error instanceof ApiError && redeem.error.status === 404)
    return <DeadLink what="Ask for a new sign-in link from the sign-in page." />

  return (
    <div className="stack narrow">
      <h1>Sign in to Timesheets</h1>
      <Card>
        <p>Use this one-time link to sign in without a password.</p>
        {redeem.isError && <ErrorState error={redeem.error} />}
        <Button
          variant="primary"
          busy={redeem.isPending}
          onClick={() =>
            redeem.mutate(token, {
              onSuccess: async (result) => {
                await adoptToken(result.accessToken)
                navigate('/', { replace: true })
              },
            })
          }
        >
          Sign in
        </Button>
      </Card>
    </div>
  )
}
