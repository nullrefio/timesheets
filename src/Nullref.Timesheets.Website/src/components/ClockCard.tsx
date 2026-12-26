import { useEffect, useState } from 'react'
import { Button, Card, ConfirmDialog, ErrorState } from './ui'
import { SkeletonRows } from './Skeletons'
import { useToast } from './toastContext'
import { useClock, useDiscardClock, usePunchClock } from '../lib/queries'
import type { ClockPunchKind } from '../lib/api'
import { elapsed, locationLabel, readPosition, utcMs } from '../lib/clock'
import { formatMinutes, formatTime } from '../lib/format'

/** A session this old cannot be clocked out (a shift is at most 24 hours); the person discards it and types the shift in the week. */
const STALE_MS = 24 * 3600 * 1000

/** Re-renders every second while `active`, so the timer counts up without any server call. */
function useNow(active: boolean): number {
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    if (!active) return
    setNow(Date.now())
    const id = window.setInterval(() => setNow(Date.now()), 1000)
    return () => window.clearInterval(id)
  }, [active])
  return now
}

/**
 * The time clock on My week: one big button to clock in, which becomes Clock out with a running timer, and an optional break.
 * The browser is asked for a position with each punch; refusing is fine, the punch is then recorded as "location not shared".
 */
export function ClockCard() {
  const clock = useClock()
  const punch = usePunchClock()
  const discard = useDiscardClock()
  const toast = useToast()
  const [assignmentId, setAssignmentId] = useState('')
  const [locating, setLocating] = useState(false)
  const [confirmDiscard, setConfirmDiscard] = useState(false)
  const clockedIn = clock.data?.isClockedIn ?? false
  const now = useNow(clockedIn)

  if (clock.isPending) return <SkeletonRows rows={2} label="Loading the time clock..." />
  if (clock.isError) return <ErrorState error={clock.error} retry={() => void clock.refetch()} />

  const status = clock.data
  if (!status.isClockedIn && status.choices.length === 0) return null

  const chosen = assignmentId || (status.choices.length === 1 ? status.choices[0].assignmentId : '')
  const startedMs = status.clockedInUtc ? utcMs(status.clockedInUtc) : now
  const stale = status.isClockedIn && now - startedMs > STALE_MS
  const busy = locating || punch.isPending

  async function send(kind: ClockPunchKind) {
    setLocating(true)
    const position = await readPosition()
    setLocating(false)
    punch.mutate(
      { kind, assignmentId: kind === 'ClockIn' ? chosen : undefined, ...position },
      {
        onSuccess: (result) => {
          if (kind === 'ClockOut' && result.shiftEntry) {
            const entry = result.shiftEntry
            toast.show(
              `Shift saved: ${formatTime(entry.start)} to ${formatTime(entry.end)}, ${formatMinutes(entry.paidMinutes)} paid.`,
            )
          }
        },
      },
    )
  }

  return (
    <Card title="Time clock">
      {status.isClockedIn ? (
        <div className="stack clock">
          <p>
            Clocked in at <strong>{status.facilityName}</strong>
            {status.clockedInLocal ? ` since ${formatTime(status.clockedInLocal)}` : ''}.
          </p>
          <p className="clock-timer" role="timer" aria-label="Time clocked in">
            {elapsed(now - startedMs)}
          </p>
          {status.onBreak && <p className="muted">On a break. It is not paid.</p>}
          {!status.onBreak && status.breakMinutes > 0 && (
            <p className="muted">{formatMinutes(status.breakMinutes)} of break so far.</p>
          )}
          {status.locationStatus === 'Outside' && (
            <p className="clock-flag">
              You clocked in outside the facility area. The punch is kept; your approver will see
              where it was made.
            </p>
          )}
          {status.locationStatus && status.locationStatus !== 'Outside' && (
            <p className="muted">{locationLabel(status.locationStatus)}</p>
          )}
          {stale ? (
            <>
              <p role="alert">
                This session is more than 24 hours old, so it cannot be clocked out. Discard it and
                enter the shift in your week.
              </p>
              <div className="row">
                <Button variant="danger" onClick={() => setConfirmDiscard(true)}>
                  Discard this session
                </Button>
              </div>
            </>
          ) : (
            <div className="row clock-actions">
              <Button variant="primary" size="lg" busy={busy} onClick={() => void send('ClockOut')}>
                Clock out
              </Button>
              <Button
                busy={busy}
                onClick={() => void send(status.onBreak ? 'BreakEnd' : 'BreakStart')}
              >
                {status.onBreak ? 'End break' : 'Start break'}
              </Button>
            </div>
          )}
        </div>
      ) : (
        <div className="stack clock">
          {status.choices.length > 1 && (
            <div className="field">
              <label htmlFor="clock-assignment">Assignment</label>
              <select
                id="clock-assignment"
                value={chosen}
                onChange={(e) => setAssignmentId(e.target.value)}
              >
                <option value="">Choose where you are working</option>
                {status.choices.map((c) => (
                  <option key={c.assignmentId} value={c.assignmentId}>
                    {c.facilityName}
                    {c.title ? `: ${c.title}` : ''}
                  </option>
                ))}
              </select>
            </div>
          )}
          <div className="row clock-actions">
            <Button
              variant="primary"
              size="lg"
              busy={busy}
              disabled={!chosen}
              onClick={() => void send('ClockIn')}
            >
              Clock in
            </Button>
          </div>
          <p className="muted">
            Your browser may ask to share your location. You can say no: the punch is then recorded
            as location not shared.
          </p>
        </div>
      )}
      {punch.isError && <ErrorState error={punch.error} />}
      {discard.isError && <ErrorState error={discard.error} />}
      <ConfirmDialog
        open={confirmDiscard}
        title="Discard this clock session?"
        consequence={
          <p>
            The clock-in and any breaks are removed and no shift is created. Add the shift by hand
            in your week.
          </p>
        }
        confirmLabel="Discard"
        danger
        busy={discard.isPending}
        onCancel={() => setConfirmDiscard(false)}
        onConfirm={() => discard.mutate(undefined, { onSuccess: () => setConfirmDiscard(false) })}
      />
    </Card>
  )
}
