import { useEffect, useMemo, useState } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { ApiError } from '../lib/api'
import type { ShiftEntry, ShiftType, Timesheet, TimesheetDocument } from '../lib/api'
import { addDays, formatDay, formatHours, humanize, todayIso } from '../lib/format'
import { useBulkEntries, useCopyPrevious, useShiftTemplates } from '../lib/queries'
import {
  afterEdit,
  applySuggestions,
  applyTemplate,
  blankRow,
  describePattern,
  diffRows,
  endAfter,
  fillFromLast,
  formatClock,
  hasChanges,
  isBlank,
  repeatFrom,
  rowPaidMinutes,
  rowState,
  rowsFromEntries,
  totals,
} from '../lib/weekGrid'
import type { GridRow } from '../lib/weekGrid'
import { Button, ErrorState, Toggle } from './ui'
import { useToast } from './toastContext'
import { ShiftPatterns } from './ShiftPatterns'

const SHIFT_TYPES: ShiftType[] = ['Regular', 'OnCall', 'CallBack', 'FlatShift', 'FlatDay']
const SHEET_QUERIES = ['timesheets', 'timesheet', 'report-summary']

function indexEntries(entries: readonly ShiftEntry[]): Map<string, ShiftEntry> {
  return new Map(entries.map((e) => [e.shiftEntryId, e]))
}

function plural(count: number, word: string): string {
  return `${count} ${word}${count === 1 ? '' : 's'}`
}

/** `Add[2].Start` -> which request row, so a refusal lands on the row that caused it. */
function serverProblems(
  error: unknown,
  adds: readonly { key: string }[],
  updates: readonly { key: string }[],
): Map<string, string> {
  const problems = new Map<string, string>()
  if (!(error instanceof ApiError)) return problems
  for (const [field, messages] of Object.entries(error.errors)) {
    const match = /^(Add|Update)\[(\d+)\]/.exec(field)
    if (!match) continue
    const list = match[1] === 'Add' ? adds : updates
    const row = list[Number(match[2])]
    if (row && !problems.has(row.key)) problems.set(row.key, messages[0] ?? error.message)
  }
  return problems
}

/**
 * The clinician's week as one row per shift: type the times, press Enter to save the row, or save the whole week in one request.
 * Rows left blank are ignored. The grid keeps its own rows and applies each save's result itself, so a refetch never throws away
 * what is half typed.
 */
export function WeekGrid({
  sheet,
  onDirtyChange,
  scans = [],
  onScanApplied,
}: {
  sheet: Timesheet
  onDirtyChange?: (dirty: boolean) => void
  /** The week's scans; the ones the reader understood offer to fill the grid. Filling never saves. */
  scans?: readonly TimesheetDocument[]
  onScanApplied?: (documentId: string) => void
}) {
  const toast = useToast()
  const client = useQueryClient()
  const templates = useShiftTemplates(sheet.assignmentId)
  const bulk = useBulkEntries()
  const copy = useCopyPrevious()

  const [saved, setSaved] = useState(() => indexEntries(sheet.entries))
  const [rows, setRows] = useState(() =>
    rowsFromEntries(sheet.weekStart, sheet.entries, sheet.defaultBreakMinutes),
  )
  const [chosen, setChosen] = useState<string | null>(null)
  const [days, setDays] = useState<ReadonlySet<string>>(new Set())
  const [problems, setProblems] = useState<ReadonlyMap<string, string>>(new Map())
  const [copyNotes, setCopyNotes] = useState<string[]>([])
  const [showPatterns, setShowPatterns] = useState(false)
  const [scanNote, setScanNote] = useState<string | null>(null)

  const zone = sheet.timeZoneId
  const today = todayIso()
  const changes = useMemo(() => diffRows(rows, saved), [rows, saved])
  const dirty = hasChanges(changes)
  const sums = useMemo(() => totals(rows, zone), [rows, zone])
  const weekDays = useMemo(
    () => Array.from({ length: 7 }, (_, i) => addDays(sheet.weekStart, i)),
    [sheet.weekStart],
  )
  const last = sheet.lastShift ?? null

  useEffect(() => onDirtyChange?.(dirty), [dirty, onDirtyChange])

  function patch(key: string, change: Partial<GridRow>) {
    setRows((list) => list.map((r) => (r.key === key ? afterEdit(r, change) : r)))
    setProblems((map) => {
      if (!map.has(key)) return map
      const next = new Map(map)
      next.delete(key)
      return next
    })
  }

  function save(only?: ReadonlySet<string>) {
    const plan = diffRows(rows, saved, only)
    if (plan.invalid.length > 0) {
      setProblems(new Map(plan.invalid.map((p) => [p.key, p.message])))
      toast.show('Fix the rows marked below, or clear them, then save again.', 'error')
      return
    }
    if (plan.add.length + plan.update.length + plan.remove.length === 0) {
      if (!only) toast.show('Nothing to save.')
      return
    }
    bulk.mutate(
      {
        id: sheet.timesheetId,
        body: {
          add: plan.add.map((c) => c.body),
          update: plan.update.map((c) => ({ shiftEntryId: c.shiftEntryId, entry: c.body })),
          deleteIds: plan.remove.map((c) => c.shiftEntryId),
        },
      },
      {
        onSuccess: (result) => {
          setSaved((map) => {
            const next = new Map(map)
            result.added.forEach((e) => next.set(e.shiftEntryId, e))
            result.updated.forEach((e) => next.set(e.shiftEntryId, e))
            result.deletedIds.forEach((id) => next.delete(id))
            return next
          })
          setRows((list) =>
            list.map((r) => {
              const addAt = plan.add.findIndex((c) => c.key === r.key)
              const done = (row: GridRow): GridRow => ({ ...row, suggested: false, uncertain: [] })
              if (addAt >= 0) return done({ ...r, entryId: result.added[addAt].shiftEntryId })
              if (plan.remove.some((c) => c.key === r.key)) return { ...r, entryId: null }
              if (plan.update.some((c) => c.key === r.key)) return done(r)
              return r
            }),
          )
          setProblems(new Map())
          const count = plan.add.length + plan.update.length + plan.remove.length
          toast.show(`Saved ${plural(count, 'change')}.`)
          SHEET_QUERIES.forEach((q) => void client.invalidateQueries({ queryKey: [q] }))
        },
        onError: (error) => {
          const found = serverProblems(error, plan.add, plan.update)
          setProblems(found)
          if (found.size === 0) toast.show('The week could not be saved.', 'error')
          else toast.show('Nothing was saved. Fix the rows marked below.', 'error')
        },
      },
    )
  }

  function discard() {
    setRows(rowsFromEntries(sheet.weekStart, [...saved.values()], sheet.defaultBreakMinutes))
    setProblems(new Map())
  }

  function fillFromScan(scan: TimesheetDocument) {
    const shifts = scan.suggestion?.shifts ?? []
    const result = applySuggestions(rows, shifts, sheet.defaultBreakMinutes)
    setRows(result.rows)
    setScanNote(
      result.applied === 0
        ? 'No days were filled: the days on the scan already have hours.'
        : `Filled ${plural(result.applied, 'shift')} from the scan${
            result.skipped > 0
              ? `; ${plural(result.skipped, 'shift')} left out because that day already has hours`
              : ''
          }. Check the highlighted rows, then press Save week.`,
    )
    onScanApplied?.(scan.documentId)
  }

  function applyPattern() {
    const template = templates.data?.find((t) => t.shiftTemplateId === chosen)
    if (!template || days.size === 0) return
    setRows((list) => {
      const seen = new Set<string>()
      return list.map((r) => {
        if (!days.has(r.day) || seen.has(r.day)) return r
        seen.add(r.day)
        return applyTemplate(r, template)
      })
    })
  }

  function copyLastWeek() {
    copy.mutate(sheet.timesheetId, {
      onSuccess: (result) => {
        if (result.nothingToCopy) {
          toast.show('Last week has no shifts to copy.')
          setCopyNotes([])
          return
        }
        const next = new Map(saved)
        result.copied.forEach((e) => next.set(e.shiftEntryId, e))
        setSaved(next)
        setRows(rowsFromEntries(sheet.weekStart, [...next.values()], sheet.defaultBreakMinutes))
        setCopyNotes(
          result.skipped.map(
            (s) =>
              `${formatDay(s.start.slice(0, 10))}, ${formatClock(Number(s.start.slice(11, 13)) * 60 + Number(s.start.slice(14, 16)))}: ${s.reason}`,
          ),
        )
        toast.show(
          result.skipped.length === 0
            ? `Copied ${plural(result.copied.length, 'shift')} from last week.`
            : `Copied ${plural(result.copied.length, 'shift')}. ${result.skipped.length} could not be copied.`,
        )
        SHEET_QUERIES.forEach((q) => void client.invalidateQueries({ queryKey: [q] }))
      },
      onError: () => toast.show('Last week could not be copied.', 'error'),
    })
  }

  function addRowAfter(row: GridRow) {
    setRows((list) => {
      const at = list.findIndex((r) => r.key === row.key)
      return [
        ...list.slice(0, at + 1),
        blankRow(row.day, sheet.defaultBreakMinutes),
        ...list.slice(at + 1),
      ]
    })
  }

  function clear(row: GridRow) {
    if (row.entryId === null && rows.filter((r) => r.day === row.day).length > 1) {
      setRows((list) => list.filter((r) => r.key !== row.key))
    } else {
      patch(row.key, {
        start: '',
        end: '',
        unit: '',
        note: '',
        shiftType: 'Regular',
        breakMinutes: String(sheet.defaultBreakMinutes),
        suggested: false,
        uncertain: [],
      })
    }
  }

  function yesterdayOf(row: GridRow): GridRow | undefined {
    const before = addDays(row.day, -1)
    return [...rows]
      .reverse()
      .find((r) => r.day === before && !isBlank(r) && rowState(r).kind === 'ok')
  }

  const readable = scans.filter(
    (s) => s.extractionStatus === 'Succeeded' && (s.suggestion?.shifts.length ?? 0) > 0,
  )
  const chosenTemplate = templates.data?.find((t) => t.shiftTemplateId === chosen)
  const firstOfDay = (row: GridRow) => rows.find((r) => r.day === row.day)?.key === row.key
  const lastOfDay = (row: GridRow) =>
    [...rows].reverse().find((r) => r.day === row.day)?.key === row.key

  return (
    <div className="stack week-grid">
      <div className="stack" aria-label="Shift patterns">
        <div className="row row-between">
          <strong>Shift patterns</strong>
          <Button
            variant="quiet"
            onClick={() => setShowPatterns((v) => !v)}
            aria-expanded={showPatterns}
          >
            {showPatterns ? 'Done with patterns' : 'Edit patterns'}
          </Button>
        </div>
        {templates.data && templates.data.length > 0 && (
          <div
            className="chips"
            role="group"
            aria-label="Pick a pattern, tick the days, then apply"
          >
            {templates.data.map((t) => (
              <button
                key={t.shiftTemplateId}
                type="button"
                className="chip"
                aria-pressed={chosen === t.shiftTemplateId}
                title={describePattern(t)}
                onClick={() => setChosen(chosen === t.shiftTemplateId ? null : t.shiftTemplateId)}
              >
                {t.name}
              </button>
            ))}
          </div>
        )}
        {templates.data && templates.data.length === 0 && !showPatterns && (
          <p className="muted">
            Add a shift pattern such as "Days 7a-7p" to fill a day with one click.
          </p>
        )}
        {chosenTemplate && (
          <div className="row" role="group" aria-label={`Days for ${chosenTemplate.name}`}>
            {weekDays.map((day) => (
              <Toggle
                key={day}
                checked={days.has(day)}
                label={formatDay(day).split(' ')[0]}
                onChange={(on) =>
                  setDays((set) => {
                    const next = new Set(set)
                    if (on) next.add(day)
                    else next.delete(day)
                    return next
                  })
                }
              />
            ))}
            <Button variant="primary" disabled={days.size === 0} onClick={applyPattern}>
              Apply to days
            </Button>
          </div>
        )}
        {showPatterns && (
          <ShiftPatterns
            assignmentId={sheet.assignmentId}
            defaultBreak={sheet.defaultBreakMinutes}
          />
        )}
      </div>

      {readable.length > 0 && (
        <div className="stack scan-suggest" aria-label="Hours read from your scan">
          {readable.map((scan) => (
            <div key={scan.documentId} className="row row-between">
              <div>
                <strong>{scan.fileName}</strong>
                <div className="muted">
                  {plural(scan.suggestion?.shifts.length ?? 0, 'shift')} read from the scan
                  {scan.suggestion?.signerName ? `. Signed by ${scan.suggestion.signerName}` : ''}.
                </div>
                {scan.suggestion?.notes && <div className="muted">{scan.suggestion.notes}</div>}
              </div>
              <Button variant="primary" onClick={() => fillFromScan(scan)}>
                Fill the week from this scan
              </Button>
            </div>
          ))}
          {scanNote && <p role="status">{scanNote}</p>}
        </div>
      )}

      <div className="table-wrap">
        <table className="grid-table">
          <caption className="skip">
            Shifts for the week. Type times like 7a and 7p. Press Enter in a row to save it.
          </caption>
          <thead>
            <tr>
              <th scope="col">Day</th>
              <th scope="col">Start</th>
              <th scope="col">End</th>
              <th scope="col">Break (min)</th>
              <th scope="col">Type</th>
              <th scope="col">Unit</th>
              <th scope="col" className="num">
                Paid (h)
              </th>
              <th scope="col">
                <span className="skip">Actions</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {rows.map((row) => {
              const state = rowState(row)
              const label = formatDay(row.day)
              const paid = rowPaidMinutes(row, zone)
              const problem = problems.get(row.key) ?? undefined
              const yesterday = row.day === today && firstOfDay(row) ? yesterdayOf(row) : undefined
              const onKey = (e: React.KeyboardEvent) => {
                if (e.key === 'Enter') {
                  e.preventDefault()
                  save(new Set([row.key]))
                }
              }
              return (
                <RowFragment key={row.key}>
                  <tr
                    data-suggested={row.suggested || undefined}
                    data-dirty={
                      changes.add.some((c) => c.key === row.key) ||
                      changes.update.some((c) => c.key === row.key) ||
                      changes.remove.some((c) => c.key === row.key) ||
                      undefined
                    }
                  >
                    <th scope="row" data-label="Day">
                      {firstOfDay(row) ? (
                        label
                      ) : (
                        <span className="skip">{label}, another shift</span>
                      )}
                      {firstOfDay(row) && sums.byDay[row.day] !== undefined && (
                        <div className="muted">{formatHours(sums.byDay[row.day])} h</div>
                      )}
                      {row.suggested && (
                        <div className="badge badge-info">From scan, not saved</div>
                      )}
                      {row.suggested && row.uncertain && row.uncertain.length > 0 && (
                        <div className="muted">Check: {row.uncertain.join(', ')}</div>
                      )}
                    </th>
                    <td data-label="Start">
                      <input
                        aria-label={`${label} start`}
                        data-unsure={row.uncertain?.includes('start') || undefined}
                        value={row.start}
                        inputMode="text"
                        autoComplete="off"
                        placeholder={last ? formatClock(last.startMinute) : '7a'}
                        onChange={(e) => patch(row.key, { start: e.target.value })}
                        onBlur={() => {
                          if (row.end.trim() === '' && last) {
                            const end = endAfter(row.start, last.durationMinutes)
                            if (end) patch(row.key, { end })
                          }
                        }}
                        onKeyDown={onKey}
                      />
                    </td>
                    <td data-label="End">
                      <input
                        aria-label={`${label} end`}
                        data-unsure={row.uncertain?.includes('end') || undefined}
                        value={row.end}
                        autoComplete="off"
                        placeholder={
                          last ? formatClock(last.startMinute + last.durationMinutes) : '7p'
                        }
                        onChange={(e) => patch(row.key, { end: e.target.value })}
                        onKeyDown={onKey}
                      />
                      {state.kind === 'ok' && state.overnight && (
                        <span className="badge badge-info">+1 day</span>
                      )}
                    </td>
                    <td data-label="Break (min)">
                      <input
                        aria-label={`${label} unpaid break in minutes`}
                        data-unsure={row.uncertain?.includes('break') || undefined}
                        type="number"
                        min={0}
                        max={720}
                        inputMode="numeric"
                        value={row.breakMinutes}
                        onChange={(e) => patch(row.key, { breakMinutes: e.target.value })}
                        onKeyDown={onKey}
                      />
                    </td>
                    <td data-label="Type">
                      <select
                        aria-label={`${label} shift type`}
                        value={row.shiftType}
                        onChange={(e) => patch(row.key, { shiftType: e.target.value as ShiftType })}
                        onKeyDown={onKey}
                      >
                        {SHIFT_TYPES.map((t) => (
                          <option key={t} value={t}>
                            {humanize(t)}
                          </option>
                        ))}
                      </select>
                    </td>
                    <td data-label="Unit">
                      <input
                        aria-label={`${label} unit`}
                        data-unsure={row.uncertain?.includes('unit') || undefined}
                        value={row.unit}
                        maxLength={100}
                        onChange={(e) => patch(row.key, { unit: e.target.value })}
                        onKeyDown={onKey}
                      />
                    </td>
                    <td className="num" data-label="Paid (h)">
                      {paid === null ? '' : formatHours(paid)}
                    </td>
                    <td data-label="">
                      <div className="row">
                        {isBlank(row) && last && firstOfDay(row) && (
                          <Button
                            variant="quiet"
                            aria-label={`${label} use the usual shift`}
                            onClick={() => patch(row.key, fillFromLast(row, last))}
                          >
                            Usual {formatClock(last.startMinute)}-
                            {formatClock(last.startMinute + last.durationMinutes)}
                          </Button>
                        )}
                        {yesterday && isBlank(row) && (
                          <Button
                            variant="quiet"
                            onClick={() => patch(row.key, repeatFrom(yesterday, row))}
                          >
                            Repeat yesterday
                          </Button>
                        )}
                        <span className="icon-pair">
                          {(!isBlank(row) || row.entryId !== null) && (
                            <Button
                              variant="quiet"
                              className="btn-icon"
                              aria-label={`${label} clear`}
                              title="Clear this shift"
                              onClick={() => clear(row)}
                            >
                              <ClearIcon />
                            </Button>
                          )}
                          {lastOfDay(row) && (
                            <Button
                              variant="quiet"
                              className="btn-icon"
                              aria-label={`${label} add another shift`}
                              title="Add another shift this day"
                              onClick={() => addRowAfter(row)}
                            >
                              <AddIcon />
                            </Button>
                          )}
                        </span>
                      </div>
                    </td>
                  </tr>
                  {(problem || state.kind === 'invalid') && (
                    <tr className="grid-problem">
                      <td colSpan={8} role={problem ? 'alert' : undefined}>
                        {problem ?? (state.kind === 'invalid' ? state.message : '')}
                      </td>
                    </tr>
                  )}
                </RowFragment>
              )
            })}
          </tbody>
          <tfoot>
            <tr>
              <th scope="row" colSpan={6}>
                Week total
              </th>
              <td className="num">{formatHours(sums.week)}</td>
              <td />
            </tr>
          </tfoot>
        </table>
      </div>

      {copyNotes.length > 0 && (
        <div className="state" role="status">
          <p>Not copied from last week:</p>
          <ul className="list">
            {copyNotes.map((n) => (
              <li key={n}>{n}</li>
            ))}
          </ul>
          <Button variant="quiet" onClick={() => setCopyNotes([])}>
            Dismiss
          </Button>
        </div>
      )}

      <div className="row row-between">
        <Button
          onClick={copyLastWeek}
          busy={copy.isPending}
          disabled={dirty}
          title={dirty ? 'Save your changes first' : undefined}
        >
          Copy last week
        </Button>
        <div className="row">
          {dirty && <span className="muted">Unsaved changes</span>}
          <Button onClick={discard} disabled={!dirty}>
            Discard changes
          </Button>
          <Button variant="primary" onClick={() => save()} busy={bulk.isPending} disabled={!dirty}>
            Save week
          </Button>
        </div>
      </div>
      {bulk.isError && problems.size === 0 && <ErrorState error={bulk.error} />}
      {copy.isError && <ErrorState error={copy.error} />}
    </div>
  )
}

function ClearIcon() {
  return (
    <svg viewBox="0 0 24 24" width="18" height="18" aria-hidden="true" focusable="false">
      <path
        d="M6 6l12 12M18 6L6 18"
        fill="none"
        stroke="currentColor"
        strokeWidth="2"
        strokeLinecap="round"
      />
    </svg>
  )
}

function AddIcon() {
  return (
    <svg viewBox="0 0 24 24" width="18" height="18" aria-hidden="true" focusable="false">
      <path
        d="M12 5v14M5 12h14"
        fill="none"
        stroke="currentColor"
        strokeWidth="2"
        strokeLinecap="round"
      />
    </svg>
  )
}

/** A keyed pair of table rows. */
function RowFragment({ children }: { children: React.ReactNode }) {
  return <>{children}</>
}
