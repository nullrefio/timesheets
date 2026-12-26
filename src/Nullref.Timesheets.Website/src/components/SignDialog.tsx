import { useEffect, useState } from 'react'
import { ApiError } from '../lib/api'
import { ConfirmDialog, Field, Toggle } from './ui'

/** The statement a clinician certifies when submitting. The server stores the exact wording it shows. */
export const CLINICIAN_STATEMENT = 'I certify these hours and expenses are accurate.'

/**
 * A confirmation that signs: an optional "I certify" box and a typed full name. The dialog stays open when the server refuses the
 * name, so the person can fix it without losing their place.
 */
export function SignDialog({
  open,
  title,
  intro,
  statement,
  nameRequired,
  confirmLabel,
  busy,
  error,
  onCancel,
  onConfirm,
}: {
  open: boolean
  title: string
  intro: string
  /** Shown with a tick box that must be ticked. Omit for a dialog that only asks for the name. */
  statement?: string
  nameRequired: boolean
  confirmLabel: string
  busy?: boolean
  error?: unknown
  onCancel: () => void
  onConfirm: (fullName: string) => void
}) {
  const [certified, setCertified] = useState(false)
  const [name, setName] = useState('')

  // Every opening starts clean: a signature is never carried over from the last time.
  useEffect(() => {
    if (open) {
      setCertified(false)
      setName('')
    }
  }, [open])

  // The dialog stays open on a refusal, so whatever the server said is shown here rather than lost behind it.
  const fieldError =
    error instanceof ApiError
      ? (error.errors.FullName?.[0] ?? error.errors.Certified?.[0] ?? error.message)
      : undefined
  const ready = (!statement || certified) && (!nameRequired || name.trim() !== '')

  return (
    <ConfirmDialog
      open={open}
      title={title}
      consequence={
        <>
          <p>{intro}</p>
          {statement && <Toggle checked={certified} onChange={setCertified} label={statement} />}
          <Field label={nameRequired ? 'Your full name' : 'Your full name (optional)'}>
            {(id) => (
              <input
                id={id}
                autoComplete="name"
                value={name}
                aria-invalid={fieldError ? true : undefined}
                onChange={(e) => setName(e.target.value)}
              />
            )}
          </Field>
          {fieldError && (
            <p role="alert" className="state state-error">
              {fieldError}
            </p>
          )}
        </>
      }
      confirmLabel={confirmLabel}
      busy={busy}
      disabled={!ready}
      onCancel={onCancel}
      onConfirm={() => ready && onConfirm(name.trim())}
    />
  )
}
