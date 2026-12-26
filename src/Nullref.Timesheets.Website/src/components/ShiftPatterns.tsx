import { useState } from 'react'
import type { FormEvent } from 'react'
import { useDeleteShiftTemplate, useSaveShiftTemplate, useShiftTemplates } from '../lib/queries'
import type { ShiftTemplate, ShiftType } from '../lib/api'
import { humanize } from '../lib/format'
import { describePattern, formatClock, patternLength } from '../lib/weekGrid'
import { Button, ErrorState, Field } from './ui'
import { SkeletonRows } from './Skeletons'

const SHIFT_TYPES: ShiftType[] = ['Regular', 'OnCall', 'CallBack', 'FlatShift', 'FlatDay']

/**
 * The shift patterns on an assignment: list, add, change and delete. The clinician sees them as chips in the week grid;
 * agency staff manage them on the assignment.
 */
export function ShiftPatterns({
  assignmentId,
  defaultBreak = 30,
}: {
  assignmentId: string
  defaultBreak?: number
}) {
  const patterns = useShiftTemplates(assignmentId)
  const save = useSaveShiftTemplate()
  const remove = useDeleteShiftTemplate()
  const [editing, setEditing] = useState<ShiftTemplate | 'new' | null>(null)

  return (
    <div className="stack">
      {patterns.isPending && <SkeletonRows rows={2} label="Loading shift patterns..." />}
      {patterns.isError && (
        <ErrorState error={patterns.error} retry={() => void patterns.refetch()} />
      )}
      {patterns.data && patterns.data.length === 0 && editing === null && (
        <p className="muted">
          No shift patterns yet. A pattern such as "Days 7a-7p" fills in a day with one click.
        </p>
      )}
      {patterns.data && patterns.data.length > 0 && (
        <ul className="list" aria-label="Shift patterns">
          {patterns.data.map((t) => (
            <li key={t.shiftTemplateId} className="row row-between">
              <span>
                <strong>{t.name}</strong>{' '}
                <span className="muted">
                  {describePattern(t)}
                  {t.unit ? `, ${t.unit}` : ''}
                  {t.shiftType !== 'Regular' ? `, ${humanize(t.shiftType)}` : ''}
                </span>
              </span>
              <span className="row">
                <Button variant="quiet" onClick={() => setEditing(t)}>
                  Edit
                </Button>
                <Button
                  variant="quiet"
                  busy={remove.isPending && remove.variables?.id === t.shiftTemplateId}
                  aria-label={`Delete ${t.name}`}
                  onClick={() => remove.mutate({ assignmentId, id: t.shiftTemplateId })}
                >
                  Delete
                </Button>
              </span>
            </li>
          ))}
        </ul>
      )}
      {remove.isError && <ErrorState error={remove.error} />}
      {editing === null ? (
        <div>
          <Button onClick={() => setEditing('new')}>Add a shift pattern</Button>
        </div>
      ) : (
        <PatternForm
          // A new key resets the form's fields when a different pattern is chosen.
          key={editing === 'new' ? 'new' : editing.shiftTemplateId}
          initial={editing === 'new' ? undefined : editing}
          defaultBreak={defaultBreak}
          busy={save.isPending}
          error={save.error}
          onCancel={() => setEditing(null)}
          onSubmit={(body) =>
            save.mutate(
              { assignmentId, id: editing === 'new' ? undefined : editing.shiftTemplateId, body },
              { onSuccess: () => setEditing(null) },
            )
          }
        />
      )}
    </div>
  )
}

function PatternForm({
  initial,
  defaultBreak,
  busy,
  error,
  onSubmit,
  onCancel,
}: {
  initial?: ShiftTemplate
  defaultBreak: number
  busy: boolean
  error: unknown
  onSubmit: (body: {
    name: string
    startMinute: number
    durationMinutes: number
    unpaidBreakMinutes: number
    shiftType: ShiftType
    unit: string | null
  }) => void
  onCancel: () => void
}) {
  const [name, setName] = useState(initial?.name ?? '')
  const [start, setStart] = useState(initial ? formatClock(initial.startMinute) : '')
  const [end, setEnd] = useState(
    initial ? formatClock(initial.startMinute + initial.durationMinutes) : '',
  )
  const [breakMinutes, setBreakMinutes] = useState(
    String(initial?.unpaidBreakMinutes ?? defaultBreak),
  )
  const [shiftType, setShiftType] = useState<ShiftType>(initial?.shiftType ?? 'Regular')
  const [unit, setUnit] = useState(initial?.unit ?? '')
  const [problem, setProblem] = useState<string | null>(null)

  function submit(event: FormEvent) {
    event.preventDefault()
    const length = patternLength(start, end)
    const breakValue = Number(breakMinutes)
    if (!name.trim()) return setProblem('Give the pattern a name.')
    if (!length) return setProblem('Use start and end times like 7a and 7p, or 19:00 and 07:00.')
    if (!Number.isInteger(breakValue) || breakValue < 0 || breakValue >= length.durationMinutes)
      return setProblem('The break must be a number of minutes shorter than the shift.')
    setProblem(null)
    onSubmit({
      name: name.trim(),
      ...length,
      unpaidBreakMinutes: breakValue,
      shiftType,
      unit: unit.trim() || null,
    })
  }

  return (
    <form
      className="stack"
      onSubmit={submit}
      aria-label={initial ? 'Change shift pattern' : 'New shift pattern'}
    >
      <div className="form-grid">
        <Field label="Name" hint='For example "Days 7a-7p".'>
          {(id) => (
            <input id={id} value={name} maxLength={60} onChange={(e) => setName(e.target.value)} />
          )}
        </Field>
        <Field label="Starts" hint="7a, 7:30p or 19:00">
          {(id) => <input id={id} value={start} onChange={(e) => setStart(e.target.value)} />}
        </Field>
        <Field label="Ends" hint="Earlier than the start means the next day.">
          {(id) => <input id={id} value={end} onChange={(e) => setEnd(e.target.value)} />}
        </Field>
        <Field label="Unpaid break (minutes)">
          {(id) => (
            <input
              id={id}
              type="number"
              min={0}
              max={720}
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
            <input id={id} value={unit} maxLength={100} onChange={(e) => setUnit(e.target.value)} />
          )}
        </Field>
      </div>
      {problem && (
        <p role="alert" className="field-error">
          {problem}
        </p>
      )}
      {error != null && <ErrorState error={error} />}
      <div className="row row-end">
        <Button onClick={onCancel}>Cancel</Button>
        <Button type="submit" variant="primary" busy={busy}>
          {initial ? 'Save pattern' : 'Add pattern'}
        </Button>
      </div>
    </form>
  )
}
