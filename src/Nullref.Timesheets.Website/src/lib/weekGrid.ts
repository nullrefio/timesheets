import type { SaveShiftEntry, ShiftEntry, ShiftTemplate, ShiftType, SuggestedShift } from './api'
import { addDays } from './format'

/**
 * The week grid's model, kept apart from the component so it can be tested without a browser: reading typed times, the
 * overnight rule, zone-aware minutes, and turning the rows back into the one bulk request.
 */

export interface GridRow {
  /** Stable React key; not sent to the server. */
  key: string
  /** The calendar date the shift starts on, `2026-10-05`. */
  day: string
  /** The saved entry this row edits, or null for a row that has never been saved. */
  entryId: string | null
  start: string
  end: string
  breakMinutes: string
  shiftType: ShiftType
  unit: string
  note: string
  /** True for a row filled in from a scan and not yet saved: it is shown highlighted for review. */
  suggested?: boolean
  /** The fields of a suggested row the reader was unsure of (`start`, `end`, `break`, `unit`, `date`); each clears when the person edits it. */
  uncertain?: readonly string[]
}

export type RowState =
  | { kind: 'empty' }
  | { kind: 'invalid'; message: string }
  | { kind: 'ok'; startMinute: number; endMinute: number; overnight: boolean; breakMinutes: number }

/**
 * Minutes after midnight for what a person types: `7a`, `7:30p`, `7am`, `19:00`, `0700`. A bare `7` is refused because it could be
 * either end of the day. Returns null when the text is not a time.
 */
export function parseClock(text: string): number | null {
  const match = /^\s*(\d{1,2})(?::?(\d{2}))?\s*([ap])?m?\s*$/i.exec(text)
  if (!match) return null
  const hourText = match[1]
  const hour = Number(hourText)
  const minute = match[2] === undefined ? 0 : Number(match[2])
  if (minute > 59) return null
  const meridiem = match[3]?.toLowerCase()
  if (meridiem) {
    if (hour < 1 || hour > 12) return null
    return ((hour % 12) + (meridiem === 'p' ? 12 : 0)) * 60 + minute
  }
  // No am/pm: only a clear 24-hour time. `19`, `19:30`, `0700`, `07:00`, `00:00`.
  const clear = hour > 12 || hour === 0 || match[2] !== undefined
  if (!clear || hour > 23) return null
  return hour * 60 + minute
}

/** `7a`, `7:30p`, `12a`: how a time is shown in the grid and on the pattern chips. */
export function formatClock(minuteOfDay: number): string {
  const wrapped = ((minuteOfDay % 1440) + 1440) % 1440
  const hour = Math.floor(wrapped / 60)
  const minute = wrapped % 60
  const suffix = hour < 12 ? 'a' : 'p'
  const hour12 = hour % 12 === 0 ? 12 : hour % 12
  return minute === 0
    ? `${hour12}${suffix}`
    : `${hour12}:${String(minute).padStart(2, '0')}${suffix}`
}

export function isBlank(row: GridRow): boolean {
  return row.start.trim() === '' && row.end.trim() === ''
}

/** What a row says: nothing, something wrong (with words for the person), or a usable shift. Overnight is inferred when the end is not after the start. */
export function rowState(row: GridRow): RowState {
  if (isBlank(row)) return { kind: 'empty' }
  if (row.start.trim() === '') return { kind: 'invalid', message: 'Enter a start time.' }
  if (row.end.trim() === '') return { kind: 'invalid', message: 'Enter an end time.' }
  const startMinute = parseClock(row.start)
  const endMinute = parseClock(row.end)
  if (startMinute === null || endMinute === null) {
    return { kind: 'invalid', message: 'Use times like 7a, 7:30p or 19:00.' }
  }
  if (startMinute === endMinute) {
    return { kind: 'invalid', message: 'The shift must end at a different time than it starts.' }
  }
  const breakMinutes = row.breakMinutes.trim() === '' ? 0 : Number(row.breakMinutes)
  if (!Number.isInteger(breakMinutes) || breakMinutes < 0 || breakMinutes > 720) {
    return { kind: 'invalid', message: 'The break is a whole number of minutes, 0 to 720.' }
  }
  const overnight = endMinute < startMinute
  const length = (overnight ? endMinute + 1440 : endMinute) - startMinute
  if (breakMinutes >= length) {
    return { kind: 'invalid', message: 'The unpaid break must be shorter than the shift.' }
  }
  return { kind: 'ok', startMinute, endMinute, overnight, breakMinutes }
}

function two(n: number): string {
  return String(n).padStart(2, '0')
}

function localText(day: string, minuteOfDay: number): string {
  return `${day}T${two(Math.floor(minuteOfDay / 60))}:${two(minuteOfDay % 60)}:00`
}

/** The request body for a row that is `ok`. */
export function rowToSave(row: GridRow, state: Extract<RowState, { kind: 'ok' }>): SaveShiftEntry {
  return {
    start: localText(row.day, state.startMinute),
    end: localText(state.overnight ? addDays(row.day, 1) : row.day, state.endMinute),
    unpaidBreakMinutes: state.breakMinutes,
    shiftType: row.shiftType,
    unit: row.unit.trim() || null,
    note: row.note.trim() || null,
  }
}

function offsetMinutes(timeZone: string, utcMs: number): number {
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone,
    timeZoneName: 'longOffset',
  }).formatToParts(new Date(utcMs))
  const name = parts.find((p) => p.type === 'timeZoneName')?.value ?? 'GMT'
  const match = /GMT([+-])(\d{1,2})(?::(\d{2}))?/.exec(name)
  if (!match) return 0
  const sign = match[1] === '-' ? -1 : 1
  return sign * (Number(match[2]) * 60 + Number(match[3] ?? 0))
}

/** The UTC instant of a facility-local `2026-10-05T08:00:00` (lenient at daylight-saving edges, like the server). */
export function localToUtcMs(local: string, timeZone: string): number {
  const [date, time] = local.split('T')
  const [y, m, d] = date.split('-').map(Number)
  const [hh, mm] = time.split(':').map(Number)
  const asUtc = Date.UTC(y, m - 1, d, hh, mm)
  const first = offsetMinutes(timeZone, asUtc)
  let utc = asUtc - first * 60000
  const second = offsetMinutes(timeZone, utc)
  if (second !== first) utc = asUtc - second * 60000
  return utc
}

/** Paid minutes of a row in the facility's zone, so the night the clocks change shows 13 or 11 hours, not 12. Null when the row is not a shift. */
export function rowPaidMinutes(row: GridRow, timeZone: string): number | null {
  const state = rowState(row)
  if (state.kind !== 'ok') return null
  const body = rowToSave(row, state)
  const elapsed = (localToUtcMs(body.end, timeZone) - localToUtcMs(body.start, timeZone)) / 60000
  return Math.max(0, Math.round(elapsed) - state.breakMinutes)
}

/** "7a-7p, 30 min break" */
export function describePattern(
  t: Pick<ShiftTemplate, 'startMinute' | 'durationMinutes' | 'unpaidBreakMinutes'>,
): string {
  return `${formatClock(t.startMinute)}-${formatClock(t.startMinute + t.durationMinutes)}, ${t.unpaidBreakMinutes} min break`
}

let counter = 0
export function newKey(): string {
  counter += 1
  return `row-${counter}`
}

export function blankRow(day: string, breakMinutes: number): GridRow {
  return {
    key: newKey(),
    day,
    entryId: null,
    start: '',
    end: '',
    breakMinutes: String(breakMinutes),
    shiftType: 'Regular',
    unit: '',
    note: '',
  }
}

/** A saved entry as a row. The row's day is the day the shift starts. */
export function entryToRow(entry: ShiftEntry): GridRow {
  const startMinute = Number(entry.start.slice(11, 13)) * 60 + Number(entry.start.slice(14, 16))
  const endMinute = Number(entry.end.slice(11, 13)) * 60 + Number(entry.end.slice(14, 16))
  return {
    key: newKey(),
    day: entry.start.slice(0, 10),
    entryId: entry.shiftEntryId,
    start: formatClock(startMinute),
    end: formatClock(endMinute),
    breakMinutes: String(entry.unpaidBreakMinutes),
    shiftType: entry.shiftType,
    unit: entry.unit ?? '',
    note: entry.note ?? '',
  }
}

/** The seven days of the week, each with its saved shifts, or one blank row when it has none. Corrections and voids are not edited here. */
export function rowsFromEntries(
  weekStart: string,
  entries: readonly ShiftEntry[],
  defaultBreak: number,
): GridRow[] {
  const mine = entries.filter((e) => !e.isVoid && !e.adjustsEntryId)
  const rows: GridRow[] = []
  for (let i = 0; i < 7; i++) {
    const day = addDays(weekStart, i)
    const onDay = mine
      .filter((e) => e.start.slice(0, 10) === day)
      .sort((a, b) => a.start.localeCompare(b.start))
    if (onDay.length === 0) rows.push(blankRow(day, defaultBreak))
    else onDay.forEach((e) => rows.push(entryToRow(e)))
  }
  return rows
}

function sameSave(a: SaveShiftEntry, b: SaveShiftEntry): boolean {
  return (
    a.start === b.start &&
    a.end === b.end &&
    a.unpaidBreakMinutes === b.unpaidBreakMinutes &&
    a.shiftType === b.shiftType &&
    (a.unit ?? null) === (b.unit ?? null) &&
    (a.note ?? null) === (b.note ?? null)
  )
}

function entryAsSave(entry: ShiftEntry): SaveShiftEntry {
  return {
    start: entry.start,
    end: entry.end,
    unpaidBreakMinutes: entry.unpaidBreakMinutes,
    shiftType: entry.shiftType,
    unit: entry.unit ?? null,
    note: entry.note ?? null,
  }
}

export interface GridChanges {
  add: { key: string; body: SaveShiftEntry }[]
  update: { key: string; shiftEntryId: string; body: SaveShiftEntry }[]
  remove: { key: string; shiftEntryId: string }[]
  /** Rows that are filled in wrongly: the save is refused until they are fixed or cleared. */
  invalid: { key: string; message: string }[]
}

/** What saving would do, comparing the rows with the saved entries. Blank rows without an entry are ignored; a blank row that had one deletes it. */
export function diffRows(
  rows: readonly GridRow[],
  saved: ReadonlyMap<string, ShiftEntry>,
  only?: ReadonlySet<string>,
): GridChanges {
  const changes: GridChanges = { add: [], update: [], remove: [], invalid: [] }
  for (const row of rows) {
    if (only && !only.has(row.key)) continue
    const state = rowState(row)
    if (state.kind === 'empty') {
      if (row.entryId && saved.has(row.entryId))
        changes.remove.push({ key: row.key, shiftEntryId: row.entryId })
      continue
    }
    if (state.kind === 'invalid') {
      changes.invalid.push({ key: row.key, message: state.message })
      continue
    }
    const body = rowToSave(row, state)
    const original = row.entryId ? saved.get(row.entryId) : undefined
    if (!original) changes.add.push({ key: row.key, body })
    else if (!sameSave(body, entryAsSave(original)))
      changes.update.push({ key: row.key, shiftEntryId: original.shiftEntryId, body })
  }
  return changes
}

export function hasChanges(changes: GridChanges): boolean {
  return (
    changes.add.length + changes.update.length + changes.remove.length + changes.invalid.length > 0
  )
}

/** Fills a row from a shift pattern; the end is the start plus the pattern's length, so a night pattern ends the next morning. */
export function applyTemplate(row: GridRow, template: ShiftTemplate): GridRow {
  return {
    ...row,
    start: formatClock(template.startMinute),
    end: formatClock(template.startMinute + template.durationMinutes),
    breakMinutes: String(template.unpaidBreakMinutes),
    shiftType: template.shiftType,
    unit: template.unit ?? row.unit,
  }
}

/** The times of the clinician's last shift, ready for a new row. */
export function fillFromLast(
  row: GridRow,
  last: {
    startMinute: number
    durationMinutes: number
    unpaidBreakMinutes: number
    shiftType: ShiftType
    unit?: string | null
  },
): GridRow {
  return {
    ...row,
    start: formatClock(last.startMinute),
    end: formatClock(last.startMinute + last.durationMinutes),
    breakMinutes: String(last.unpaidBreakMinutes),
    shiftType: last.shiftType,
    unit: last.unit ?? '',
  }
}

/** The end time that gives `durationMinutes` after a typed start, or null when the start is not a time. */
export function endAfter(start: string, durationMinutes: number): string | null {
  const minute = parseClock(start)
  return minute === null ? null : formatClock(minute + durationMinutes)
}

/** The minutes between two typed times as a pattern would store them (the end may be the next day). */
export function patternLength(
  start: string,
  end: string,
): { startMinute: number; durationMinutes: number } | null {
  const s = parseClock(start)
  const e = parseClock(end)
  if (s === null || e === null || s === e) return null
  return { startMinute: s, durationMinutes: (e > s ? e : e + 1440) - s }
}

/** Copies the values of one row onto another day: "repeat yesterday". */
export function repeatFrom(source: GridRow, target: GridRow): GridRow {
  return {
    ...target,
    start: source.start,
    end: source.end,
    breakMinutes: source.breakMinutes,
    shiftType: source.shiftType,
    unit: source.unit,
  }
}

/** Below this confidence a suggested row's times and break are all marked for checking, whatever the reader flagged. */
export const LOW_CONFIDENCE = 0.75

export interface SuggestionResult {
  rows: GridRow[]
  /** Suggested shifts placed in the grid. */
  applied: number
  /** Shifts left out because their day already has hours (saved or typed). */
  skipped: number
}

/** The fields to mark on a suggested row: the ones the reader flagged, plus start, end and break when it was unsure of the whole row. */
export function uncertainFields(
  shift: Pick<SuggestedShift, 'confidence' | 'uncertainFields'>,
): string[] {
  const marked = new Set(shift.uncertainFields)
  if (shift.confidence < LOW_CONFIDENCE) ['start', 'end', 'break'].forEach((f) => marked.add(f))
  return [...marked]
}

/**
 * Puts a scan's suggested shifts into the grid as unsaved, highlighted rows. A day that already has hours (saved or typed) is never
 * touched, so a suggestion cannot overwrite the clinician's work; a second shift on a free day gets a new row. Nothing here saves.
 */
export function applySuggestions(
  rows: readonly GridRow[],
  shifts: readonly SuggestedShift[],
  defaultBreak: number,
): SuggestionResult {
  let next = [...rows]
  let applied = 0
  let skipped = 0
  const busy = new Set(rows.filter((r) => !isBlank(r) || r.entryId !== null).map((r) => r.day))
  const filled = new Set<string>()

  for (const shift of shifts) {
    const day = shift.date
    if (busy.has(day)) {
      skipped += 1
      continue
    }
    const start = parseClock(shift.start)
    const end = parseClock(shift.end)
    if (start === null || end === null) {
      skipped += 1
      continue
    }
    const filledRow: Partial<GridRow> = {
      start: formatClock(start),
      end: formatClock(end),
      breakMinutes: String(shift.breakMinutes ?? defaultBreak),
      unit: shift.unit ?? '',
      suggested: true,
      uncertain: uncertainFields(shift),
    }
    const at = next.findIndex((r) => r.day === day && isBlank(r) && !filled.has(r.key))
    if (at >= 0) {
      next[at] = { ...next[at], ...filledRow }
      filled.add(next[at].key)
      applied += 1
      continue
    }
    const lastOfDay = next.map((r) => r.day).lastIndexOf(day)
    if (lastOfDay < 0) {
      skipped += 1
      continue
    }
    const row = { ...blankRow(day, defaultBreak), ...filledRow }
    next = [...next.slice(0, lastOfDay + 1), row, ...next.slice(lastOfDay + 1)]
    filled.add(row.key)
    applied += 1
  }

  return { rows: next, applied, skipped }
}

/** A row after an edit: a field the person has typed in is no longer in doubt. */
export function afterEdit(row: GridRow, change: Partial<GridRow>): GridRow {
  const edited = { ...row, ...change }
  if (!row.uncertain || row.uncertain.length === 0) return edited
  const cleared = new Set<string>()
  if ('start' in change) cleared.add('start')
  if ('end' in change) cleared.add('end')
  if ('breakMinutes' in change) cleared.add('break')
  if ('unit' in change) cleared.add('unit')
  return { ...edited, uncertain: row.uncertain.filter((f) => !cleared.has(f)) }
}

export interface Totals {
  byDay: Record<string, number>
  week: number
}

export function totals(rows: readonly GridRow[], timeZone: string): Totals {
  const byDay: Record<string, number> = {}
  let week = 0
  for (const row of rows) {
    const minutes = rowPaidMinutes(row, timeZone)
    if (minutes === null) continue
    byDay[row.day] = (byDay[row.day] ?? 0) + minutes
    week += minutes
  }
  return { byDay, week }
}
