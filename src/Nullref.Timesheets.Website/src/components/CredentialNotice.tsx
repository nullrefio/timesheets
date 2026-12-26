import { useState } from 'react'
import { useAuth } from '../auth/auth'
import type { Timesheet } from '../lib/api'
import { formatDate } from '../lib/format'
import { useOverrideCredentialGate } from '../lib/queries'
import { Button, ConfirmDialog, ErrorState } from './ui'

/**
 * What a timesheet's required credentials say: each one that did not cover a worked day, whether the facility blocks the submit or only
 * warns, and (for staff with the right) a way to clear the gate with a reason that goes on the timesheet's history.
 */
export function CredentialNotice({ sheet }: { sheet: Timesheet }) {
  const { can } = useAuth()
  const override = useOverrideCredentialGate()
  const [open, setOpen] = useState(false)
  const [reason, setReason] = useState('')

  if (sheet.credentialIssues.length === 0) return null

  const blocks = sheet.credentialGate === 'Block' && !sheet.credentialGateOverridden
  const canOverride = can('CredentialOverride') && sheet.isEditable && blocks

  return (
    <section className="card" role="alert" aria-label="Credentials">
      <header className="card-head">
        <h2>
          <span className={`badge ${blocks ? 'badge-danger' : 'badge-warning'}`}>
            <span aria-hidden="true">{blocks ? '✕' : '!'}</span>{' '}
            {blocks ? 'Credentials hold this timesheet' : 'Credentials need attention'}
          </span>
        </h2>
      </header>
      <ul>
        {sheet.credentialIssues.map((i) => (
          <li key={i.credentialTypeId}>
            {i.message} <span className="muted">(first day: {formatDate(i.date)})</span>
          </li>
        ))}
      </ul>
      {sheet.credentialGateOverridden && (
        <p className="muted">
          The agency cleared this for submission; the reason is in the history.
        </p>
      )}
      {blocks && !can('CredentialOverride') && (
        <p className="muted">
          This facility does not accept time over a missing or expired credential. Renew it under
          Credentials, or ask the agency to clear it.
        </p>
      )}
      {!blocks && !sheet.credentialGateOverridden && (
        <p className="muted">
          This facility accepts the timesheet, and its approver will see this note.
        </p>
      )}
      {canOverride && (
        <div className="row">
          <Button onClick={() => setOpen(true)}>Clear for submission</Button>
        </div>
      )}
      <ConfirmDialog
        open={open}
        title="Clear the credential gate?"
        confirmLabel="Clear for submission"
        busy={override.isPending}
        disabled={reason.trim().length < 5}
        consequence={
          <>
            <p>
              The clinician will be able to submit this timesheet even though the credentials above
              did not cover the days worked. Your name and reason are kept on its history.
            </p>
            <label htmlFor="override-reason">Reason</label>
            <textarea
              id="override-reason"
              rows={3}
              value={reason}
              onChange={(e) => setReason(e.target.value)}
            />
            {override.error && <ErrorState error={override.error} />}
          </>
        }
        onCancel={() => setOpen(false)}
        onConfirm={() =>
          override.mutate(
            { id: sheet.timesheetId, reason: reason.trim() },
            {
              onSuccess: () => {
                setOpen(false)
                setReason('')
              },
            },
          )
        }
      />
    </section>
  )
}
