import { useState } from 'react'
import type { FormEvent } from 'react'
import type { SaveShiftEntry, ShiftType, ShiftEntry } from '../lib/api'
import { humanize, toApiLocal, toInputLocal } from '../lib/format'
import { Button, Field } from './ui'

const SHIFT_TYPES: ShiftType[] = ['Regular', 'OnCall', 'CallBack', 'FlatShift', 'FlatDay']

/** Add or edit one shift. With `requireReason` it is a correction request after approval. */
export function ShiftForm({
  initial,
  defaultDay,
  requireReason,
  submitLabel,
  busy,
  onSubmit,
  onCancel,
}: {
  initial?: ShiftEntry
  defaultDay: string
  requireReason?: boolean
  submitLabel: string
  busy?: boolean
  onSubmit: (body: SaveShiftEntry, reason: string) => void
  onCancel: () => void
}) {
  const [start, setStart] = useState(initial ? toInputLocal(initial.start) : `${defaultDay}T07:00`)
  const [end, setEnd] = useState(initial ? toInputLocal(initial.end) : `${defaultDay}T19:00`)
  const [breakMinutes, setBreakMinutes] = useState(String(initial?.unpaidBreakMinutes ?? 30))
  const [shiftType, setShiftType] = useState<ShiftType>(initial?.shiftType ?? 'Regular')
  const [unit, setUnit] = useState(initial?.unit ?? '')
  const [note, setNote] = useState(initial?.note ?? '')
  const [reason, setReason] = useState('')

  function submit(event: FormEvent) {
    event.preventDefault()
    onSubmit(
      {
        start: toApiLocal(start),
        end: toApiLocal(end),
        unpaidBreakMinutes: Number(breakMinutes) || 0,
        shiftType,
        unit: unit.trim() || null,
        note: note.trim() || null,
      },
      reason.trim(),
    )
  }

  return (
    <form className="stack" onSubmit={submit}>
      <div className="form-grid">
        <Field label="Start" hint="Facility local time">
          {(id) => (
            <input
              id={id}
              type="datetime-local"
              required
              value={start}
              onChange={(e) => setStart(e.target.value)}
            />
          )}
        </Field>
        <Field label="End">
          {(id) => (
            <input
              id={id}
              type="datetime-local"
              required
              value={end}
              onChange={(e) => setEnd(e.target.value)}
            />
          )}
        </Field>
        <Field label="Unpaid break (minutes)">
          {(id) => (
            <input
              id={id}
              type="number"
              min={0}
              max={600}
              inputMode="numeric"
              value={breakMinutes}
              onChange={(e) => setBreakMinutes(e.target.value)}
            />
          )}
        </Field>
        <Field label="Shift type">
          {(id) => (
            <select
              id={id}
              value={shiftType}
              onChange={(e) => setShiftType(e.target.value as ShiftType)}
            >
              {SHIFT_TYPES.map((t) => (
                <option key={t} value={t}>
                  {humanize(t)}
                </option>
              ))}
            </select>
          )}
        </Field>
        <Field label="Unit (optional)">
          {(id) => (
            <input id={id} value={unit} onChange={(e) => setUnit(e.target.value)} maxLength={100} />
          )}
        </Field>
        <Field label="Note (optional)">
          {(id) => (
            <input id={id} value={note} onChange={(e) => setNote(e.target.value)} maxLength={500} />
          )}
        </Field>
      </div>
      {requireReason && (
        <Field label="Reason for the correction" hint="The approver sees this.">
          {(id) => (
            <textarea
              id={id}
              required
              minLength={5}
              value={reason}
              onChange={(e) => setReason(e.target.value)}
            />
          )}
        </Field>
      )}
      <div className="row row-end">
        <Button onClick={onCancel}>Cancel</Button>
        <Button type="submit" variant="primary" busy={busy}>
          {submitLabel}
        </Button>
      </div>
    </form>
  )
}
