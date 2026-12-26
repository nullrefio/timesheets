import { useState } from 'react'
import { useParams } from 'react-router-dom'
import { useApproveByLink, useLinkTimesheet, useRejectByLink } from '../lib/queries'
import { ApiError } from '../lib/api'
import { formatHours, formatWeek } from '../lib/format'
import { StatusBadge } from '../components/StatusBadge'
import { Button, Card, ConfirmDialog, ErrorState, Field, Spinner } from '../components/ui'
import { EntriesHeader, EntryRow } from '../components/Entries'
import { SignDialog } from '../components/SignDialog'

/** Public page: no sign-in, one timesheet, reached through an emailed link. */
export default function ApproveByLink() {
  // `/approve/:token` is the long link; `/a/:token` carries the short code a text message holds. The API takes either.
  const { token = '' } = useParams()
  const sheet = useLinkTimesheet(token)
  const approve = useApproveByLink(token)
  const reject = useRejectByLink(token)
  const [rejecting, setRejecting] = useState(false)
  const [signing, setSigning] = useState(false)
  const [reason, setReason] = useState('')

  if (sheet.isPending) return <Spinner label="Opening the timesheet" />
  if (sheet.isError) {
    // Unknown, used and expired links all look the same on purpose.
    if (sheet.error instanceof ApiError && sheet.error.status === 404) {
      return (
        <section className="stack" role="alert">
          <h1>This link is not valid or has already been used</h1>
          <p>Ask the clinician or the agency to send a new approval link.</p>
        </section>
      )
    }
    return <ErrorState error={sheet.error} retry={() => void sheet.refetch()} />
  }

  const t = sheet.data
  const done = approve.isSuccess || reject.isSuccess

  return (
    <div className="stack">
      <h1>Approve timesheet</h1>
      <p>
        {t.clinicianName} at {t.facilityName}, week of {formatWeek(t.weekStart, t.weekEnd)}.{' '}
        <StatusBadge status={t.status} />
      </p>
      <Card title={`Shifts (${formatHours(t.totalPaidMinutes)} paid)`}>
        <div className="table-wrap">
          <table>
            <EntriesHeader />
            <tbody>
              {t.entries.map((e) => (
                <EntryRow key={e.shiftEntryId} entry={e} />
              ))}
            </tbody>
          </table>
        </div>
      </Card>
      {(approve.isError && !signing ? approve.error : reject.error) != null && (
        <ErrorState error={approve.isError && !signing ? approve.error : reject.error} />
      )}
      {done ? (
        <p role="status" className="state">
          Thank you. Your decision is recorded and this link no longer works.
        </p>
      ) : (
        t.status === 'Submitted' && (
          <div className="row row-end">
            <Button
              variant="primary"
              busy={approve.isPending}
              onClick={() =>
                t.approverAttestationRequired ? setSigning(true) : approve.mutate({})
              }
            >
              Approve
            </Button>
            <Button variant="danger" onClick={() => setRejecting(true)}>
              Reject
            </Button>
          </div>
        )
      )}
      <SignDialog
        open={signing}
        title="Approve this timesheet?"
        intro="You are confirming that these hours and expenses are accurate. Type your full name to sign."
        nameRequired
        confirmLabel="Approve"
        busy={approve.isPending}
        error={approve.error}
        onCancel={() => setSigning(false)}
        onConfirm={(fullName) =>
          approve.mutate({ fullName }, { onSuccess: () => setSigning(false) })
        }
      />
      <ConfirmDialog
        open={rejecting}
        title="Reject this timesheet?"
        consequence={
          <>
            <p>The clinician is asked to fix the week and submit again. This link stops working.</p>
            <Field label="Reason (at least 5 characters)">
              {(id) => (
                <textarea id={id} value={reason} onChange={(e) => setReason(e.target.value)} />
              )}
            </Field>
          </>
        }
        confirmLabel="Reject"
        danger
        busy={reject.isPending}
        onCancel={() => setRejecting(false)}
        onConfirm={() =>
          reason.trim().length >= 5 &&
          reject.mutate(reason.trim(), { onSettled: () => setRejecting(false) })
        }
      />
    </div>
  )
}
