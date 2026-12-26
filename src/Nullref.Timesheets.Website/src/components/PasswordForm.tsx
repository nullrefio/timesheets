import { useState } from 'react'
import type { FormEvent } from 'react'
import { Button, Field } from './ui'

/** The rule the API enforces (PasswordPolicy), shown before the person types. */
export const PASSWORD_RULE = 'At least 10 characters, with a letter and a number.'

/**
 * Choose a password: the new one twice. The API checks the rule; this only catches a typo in the second box before the request goes.
 * `error` is whatever the server last said.
 */
export function PasswordForm({
  label = 'New password',
  submitLabel,
  busy,
  error,
  onSubmit,
  onCancel,
}: {
  label?: string
  submitLabel: string
  busy?: boolean
  error?: string | null
  onSubmit: (password: string) => void
  /** Adds a Cancel button beside the submit one, for a form inside a dialog. */
  onCancel?: () => void
}) {
  const [password, setPassword] = useState('')
  const [again, setAgain] = useState('')
  const [mismatch, setMismatch] = useState(false)

  const submit = (event: FormEvent) => {
    event.preventDefault()
    if (password !== again) {
      setMismatch(true)
      return
    }
    setMismatch(false)
    onSubmit(password)
  }

  return (
    <form className="stack" onSubmit={submit}>
      <Field label={label} hint={PASSWORD_RULE}>
        {(id) => (
          <input
            id={id}
            type="password"
            autoComplete="new-password"
            required
            minLength={10}
            value={password}
            onChange={(e) => setPassword(e.target.value)}
          />
        )}
      </Field>
      <Field label="Type it again">
        {(id) => (
          <input
            id={id}
            type="password"
            autoComplete="new-password"
            required
            value={again}
            onChange={(e) => setAgain(e.target.value)}
          />
        )}
      </Field>
      {(mismatch || error) && (
        <p role="alert" className="state state-error">
          {mismatch ? 'The two passwords are not the same.' : error}
        </p>
      )}
      <div className="row row-end">
        {onCancel && <Button onClick={onCancel}>Cancel</Button>}
        <Button type="submit" variant="primary" busy={busy}>
          {submitLabel}
        </Button>
      </div>
    </form>
  )
}
