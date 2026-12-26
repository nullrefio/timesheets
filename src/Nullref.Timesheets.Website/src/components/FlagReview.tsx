import { useState } from 'react'
import type { TimesheetFlag } from '../lib/api'
import { useAcknowledgeFlag, useFlags } from '../lib/queries'
import { Button, Card, ErrorState, Field } from './ui'
import { SkeletonRows } from './Skeletons'
import { formatUtc } from '../lib/format'

/**
 * What looks unusual about this week, for the person deciding. Flags never block approval; acknowledging one records
 * that someone looked, and who, and why.
 */
export function FlagReview({ id, canAcknowledge }: { id: string; canAcknowledge: boolean }) {
  const flags = useFlags(id)
  const acknowledge = useAcknowledgeFlag()
  const [open, setOpen] = useState<string | null>(null)
  const [note, setNote] = useState('')

  if (flags.isPending) return <SkeletonRows rows={2} label="Loading flags..." />
  if (flags.isError) return <ErrorState error={flags.error} retry={() => void flags.refetch()} />
  if (flags.data.length === 0) return null

  const submitAck = (f: TimesheetFlag) =>
    acknowledge.mutate(
      { id, flagId: f.flagId, note },
      {
        onSuccess: () => {
          setOpen(null)
          setNote('')
        },
      },
    )

  const unread = flags.data.filter((f) => !f.isAcknowledged).length
  return (
    <Card title={`Review (${unread} open)`}>
      <ul className="list">
        {flags.data.map((f) => (
          <li key={f.flagId} data-flag-kind={f.kind}>
            <span
              className={`badge badge-${f.severity === 'Alert' ? 'danger' : f.severity === 'Warning' ? 'warning' : 'info'}`}
            >
              {f.severity}
            </span>{' '}
            {f.message}
            {f.isAcknowledged ? (
              <div className="muted">
                Reviewed by {f.acknowledgedByName}
                {f.acknowledgedUtc ? ` ${formatUtc(f.acknowledgedUtc)}` : ''}
                {f.note ? `: ${f.note}` : ''}
              </div>
            ) : (
              canAcknowledge &&
              (open === f.flagId ? (
                <div className="stack">
                  <Field label="Note (optional)">
                    {(fid) => (
                      <input
                        id={fid}
                        value={note}
                        maxLength={500}
                        onChange={(e) => setNote(e.target.value)}
                      />
                    )}
                  </Field>
                  <div className="row">
                    <Button
                      variant="primary"
                      busy={acknowledge.isPending}
                      onClick={() => submitAck(f)}
                    >
                      Mark reviewed
                    </Button>
                    <Button variant="quiet" onClick={() => setOpen(null)}>
                      Cancel
                    </Button>
                  </div>
                  {acknowledge.isError && <ErrorState error={acknowledge.error} />}
                </div>
              ) : (
                <div>
                  <Button
                    variant="quiet"
                    onClick={() => {
                      setOpen(f.flagId)
                      setNote('')
                    }}
                  >
                    Acknowledge
                  </Button>
                </div>
              ))
            )}
          </li>
        ))}
      </ul>
    </Card>
  )
}
