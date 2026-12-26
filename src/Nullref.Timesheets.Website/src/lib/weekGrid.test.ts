import { describe, expect, it } from 'vitest'
import type { ShiftEntry, ShiftTemplate, SuggestedShift } from './api'
import {
  afterEdit,
  applySuggestions,
  applyTemplate,
  blankRow,
  diffRows,
  endAfter,
  entryToRow,
  fillFromLast,
  formatClock,
  localToUtcMs,
  parseClock,
  patternLength,
  repeatFrom,
  rowPaidMinutes,
  rowState,
  rowToSave,
  rowsFromEntries,
  totals,
  uncertainFields,
} from './weekGrid'
import type { GridRow } from './weekGrid'

const WEEK = '2026-10-05'
const CHICAGO = 'America/Chicago'

function entry(over: Partial<ShiftEntry> & { start: string; end: string }): ShiftEntry {
  return {
    shiftEntryId: over.shiftEntryId ?? `e-${over.start}`,
    timesheetId: 't-1',
    unpaidBreakMinutes: 30,
    paidMinutes: 0,
    shiftType: 'Regular',
    isVoid: false,
    correctionStatus: 'NotApplicable',
    ...over,
  } as ShiftEntry
}

function row(over: Partial<GridRow> = {}): GridRow {
  return { ...blankRow(WEEK, 30), ...over }
}

describe('parseClock', () => {
  it.each([
    ['7a', 420],
    ['7am', 420],
    ['7:30p', 1170],
    ['12a', 0],
    ['12p', 720],
    ['19:00', 1140],
    ['0700', 420],
    ['07:30', 450],
    ['00:00', 0],
    [' 7 P ', 1140],
  ])('reads %s', (text, minutes) => expect(parseClock(text)).toBe(minutes))

  it.each(['', '7', '9', '13p', '0a', '25:00', '7:75a', 'noon', '7x'])(
    'refuses %s (a bare hour could be either end of the day)',
    (text) => expect(parseClock(text)).toBeNull(),
  )

  it('shows times the way the pattern chips do', () => {
    expect(formatClock(420)).toBe('7a')
    expect(formatClock(1170)).toBe('7:30p')
    expect(formatClock(0)).toBe('12a')
    expect(formatClock(1440 + 420)).toBe('7a')
  })
})

describe('rowState', () => {
  it('ignores a blank row', () => expect(rowState(row()).kind).toBe('empty'))

  it('infers an overnight shift when the end is earlier than the start', () => {
    const state = rowState(row({ start: '7p', end: '7a' }))
    expect(state).toMatchObject({ kind: 'ok', overnight: true })
  })

  it('keeps a same-day shift on its day', () => {
    expect(rowState(row({ start: '7a', end: '7p' }))).toMatchObject({
      kind: 'ok',
      overnight: false,
    })
  })

  it.each([
    [{ start: '7a' }, 'end time'],
    [{ end: '7p' }, 'start time'],
    [{ start: '7', end: '7p' }, 'times like'],
    [{ start: '7a', end: '7a' }, 'different time'],
    [{ start: '7a', end: '7p', breakMinutes: 'abc' }, 'whole number'],
    [{ start: '7a', end: '8a', breakMinutes: '60' }, 'shorter than the shift'],
  ])('explains a row that is wrong: %j', (over, words) => {
    const state = rowState(row(over))
    expect(state.kind).toBe('invalid')
    expect(state.kind === 'invalid' && state.message).toContain(words)
  })
})

describe('the request a row becomes', () => {
  it('puts an overnight end on the next day', () => {
    const r = row({
      day: '2026-10-06',
      start: '7p',
      end: '7:30a',
      breakMinutes: '45',
      unit: ' ICU ',
      note: '',
    })
    const state = rowState(r)
    if (state.kind !== 'ok') throw new Error('expected ok')

    expect(rowToSave(r, state)).toEqual({
      start: '2026-10-06T19:00:00',
      end: '2026-10-07T07:30:00',
      unpaidBreakMinutes: 45,
      shiftType: 'Regular',
      unit: 'ICU',
      note: null,
    })
  })
})

describe('minutes in the facility zone', () => {
  it('counts the 13-hour night when the clocks go back (Chicago, 2026-11-01)', () => {
    const night = row({ day: '2026-10-31', start: '7p', end: '7a', breakMinutes: '0' })
    expect(rowPaidMinutes(night, CHICAGO)).toBe(13 * 60)
  })

  it('counts the 11-hour night when the clocks go forward (Chicago, 2027-03-14)', () => {
    const night = row({ day: '2027-03-13', start: '7p', end: '7a', breakMinutes: '0' })
    expect(rowPaidMinutes(night, CHICAGO)).toBe(11 * 60)
  })

  it('is the plain difference on an ordinary night, less the break', () => {
    expect(rowPaidMinutes(row({ start: '7p', end: '7a', breakMinutes: '30' }), CHICAGO)).toBe(
      11 * 60 + 30,
    )
  })

  it('is null for a row that is not a shift', () => {
    expect(rowPaidMinutes(row({ start: '7a' }), CHICAGO)).toBeNull()
  })

  it('converts local times to the right instant on both sides of the change', () => {
    const before = localToUtcMs('2026-11-01T00:30:00', CHICAGO) // still daylight time, UTC-5
    const after = localToUtcMs('2026-11-01T03:00:00', CHICAGO) // standard time, UTC-6
    expect(new Date(before).toISOString()).toBe('2026-11-01T05:30:00.000Z')
    expect(new Date(after).toISOString()).toBe('2026-11-01T09:00:00.000Z')
  })

  it('sums by day and for the week', () => {
    const rows = [
      row({ day: '2026-10-05', start: '7a', end: '3:30p', breakMinutes: '30' }),
      row({ day: '2026-10-05', start: '6p', end: '8p', breakMinutes: '0' }),
      row({ day: '2026-10-06', start: '7a', end: '7p', breakMinutes: '30' }),
      row({ day: '2026-10-07' }),
    ]

    const t = totals(rows, CHICAGO)

    expect(t.byDay['2026-10-05']).toBe(8 * 60 + 120)
    expect(t.byDay['2026-10-06']).toBe(11 * 60 + 30)
    expect(t.byDay['2026-10-07']).toBeUndefined()
    expect(t.week).toBe(8 * 60 + 120 + 11 * 60 + 30)
  })
})

describe('rows and saved entries', () => {
  it('gives every day of the week a row, with a blank one for a day with no shift', () => {
    const rows = rowsFromEntries(
      WEEK,
      [
        entry({ start: '2026-10-05T07:00:00', end: '2026-10-05T19:00:00', shiftEntryId: 'a' }),
        entry({ start: '2026-10-05T20:00:00', end: '2026-10-05T23:00:00', shiftEntryId: 'b' }),
        entry({ start: '2026-10-08T19:00:00', end: '2026-10-09T07:00:00', shiftEntryId: 'c' }),
      ],
      45,
    )

    expect(rows.map((r) => r.day)).toEqual([
      '2026-10-05',
      '2026-10-05',
      '2026-10-06',
      '2026-10-07',
      '2026-10-08',
      '2026-10-09',
      '2026-10-10',
      '2026-10-11',
    ])
    expect(rows[2].breakMinutes).toBe('45')
    expect(rows[2].entryId).toBeNull()
    expect(rows[4]).toMatchObject({ start: '7p', end: '7a', entryId: 'c' })
  })

  it('leaves corrections and voided shifts out of the grid', () => {
    const rows = rowsFromEntries(
      WEEK,
      [
        entry({ start: '2026-10-05T07:00:00', end: '2026-10-05T19:00:00', isVoid: true }),
        entry({ start: '2026-10-06T07:00:00', end: '2026-10-06T19:00:00', adjustsEntryId: 'x' }),
      ],
      30,
    )
    expect(rows.every((r) => r.entryId === null)).toBe(true)
  })

  const saved = new Map<string, ShiftEntry>([
    ['a', entry({ shiftEntryId: 'a', start: '2026-10-05T07:00:00', end: '2026-10-05T19:00:00' })],
    ['b', entry({ shiftEntryId: 'b', start: '2026-10-06T07:00:00', end: '2026-10-06T19:00:00' })],
  ])

  it('ignores blank rows and rows nobody changed', () => {
    const rows = [entryToRow(saved.get('a')!), row({ day: '2026-10-07' })]
    const changes = diffRows(rows, saved)
    expect(changes).toEqual({ add: [], update: [], remove: [], invalid: [] })
  })

  it('sorts changes into adds, updates and deletes', () => {
    const changedA = { ...entryToRow(saved.get('a')!), end: '8p' }
    const clearedB = { ...entryToRow(saved.get('b')!), start: '', end: '' }
    const fresh = row({ day: '2026-10-08', start: '7p', end: '7a' })

    const changes = diffRows([changedA, clearedB, fresh], saved)

    expect(changes.update.map((c) => [c.shiftEntryId, c.body.end])).toEqual([
      ['a', '2026-10-05T20:00:00'],
    ])
    expect(changes.remove.map((c) => c.shiftEntryId)).toEqual(['b'])
    expect(changes.add.map((c) => [c.body.start, c.body.end])).toEqual([
      ['2026-10-08T19:00:00', '2026-10-09T07:00:00'],
    ])
    expect(changes.invalid).toEqual([])
  })

  it('reports a half-filled row instead of saving it, and can look at one row only', () => {
    const half = row({ day: '2026-10-08', start: '7p' })
    const good = row({ day: '2026-10-09', start: '7a', end: '7p' })

    expect(diffRows([half, good], saved).invalid).toHaveLength(1)
    expect(diffRows([half, good], saved, new Set([good.key]))).toMatchObject({
      invalid: [],
      add: [{ key: good.key }],
    })
  })
})

describe('shortcuts', () => {
  const template: ShiftTemplate = {
    shiftTemplateId: 'p-1',
    assignmentId: 'a-1',
    name: 'Nights 7p-7a',
    startMinute: 1140,
    durationMinutes: 720,
    unpaidBreakMinutes: 45,
    shiftType: 'Regular',
    unit: 'ER',
  } as ShiftTemplate

  it('applies a pattern: a night pattern ends the next morning', () => {
    const r = applyTemplate(row(), template)
    expect(r).toMatchObject({ start: '7p', end: '7a', breakMinutes: '45', unit: 'ER' })
    expect(rowState(r)).toMatchObject({ kind: 'ok', overnight: true })
  })

  it('fills a new row from the last shift', () => {
    const r = fillFromLast(row(), {
      startMinute: 420,
      durationMinutes: 600,
      unpaidBreakMinutes: 60,
      shiftType: 'OnCall',
      unit: null,
    })
    expect(r).toMatchObject({
      start: '7a',
      end: '5p',
      breakMinutes: '60',
      shiftType: 'OnCall',
      unit: '',
    })
  })

  it('suggests the end from a typed start', () => {
    expect(endAfter('7a', 720)).toBe('7p')
    expect(endAfter('7p', 720)).toBe('7a')
    expect(endAfter('x', 720)).toBeNull()
  })

  it('measures a pattern from two typed times', () => {
    expect(patternLength('7p', '7:30a')).toEqual({ startMinute: 1140, durationMinutes: 750 })
    expect(patternLength('7a', '7a')).toBeNull()
  })

  it('repeats yesterday onto today without moving the day or the saved entry', () => {
    const yesterday = row({
      day: '2026-10-05',
      start: '7a',
      end: '7p',
      breakMinutes: '30',
      unit: 'ICU',
    })
    const today = row({ day: '2026-10-06', entryId: 'keep' })

    expect(repeatFrom(yesterday, today)).toMatchObject({
      day: '2026-10-06',
      entryId: 'keep',
      start: '7a',
      end: '7p',
      unit: 'ICU',
    })
  })
})

const shift = (over: Partial<SuggestedShift> = {}): SuggestedShift => ({
  date: '2026-10-06',
  start: '07:00',
  end: '19:30',
  breakMinutes: 45,
  unit: 'ICU',
  confidence: 0.95,
  uncertainFields: [],
  ...over,
})

describe('suggestions from a scan', () => {
  const blank = () => rowsFromEntries(WEEK, [], 30)

  it('fills a blank day as an unsaved, marked row and changes nothing else', () => {
    const result = applySuggestions(blank(), [shift()], 30)

    const row = result.rows.find((r) => r.day === '2026-10-06')!
    expect(result).toMatchObject({ applied: 1, skipped: 0 })
    expect(row).toMatchObject({
      start: '7a',
      end: '7:30p',
      breakMinutes: '45',
      unit: 'ICU',
      suggested: true,
      entryId: null,
    })
    expect(result.rows.filter((r) => r.suggested)).toHaveLength(1)
    expect(result.rows).toHaveLength(7)
  })

  it('is never a change until it is saved: a suggested row is a plain add in the diff', () => {
    const { rows } = applySuggestions(blank(), [shift()], 30)

    const changes = diffRows(rows, new Map())

    expect(changes.add).toHaveLength(1)
    expect(changes.update).toHaveLength(0)
    expect(changes.remove).toHaveLength(0)
  })

  it('leaves a day alone that already has a saved shift or typed hours', () => {
    const saved = rowsFromEntries(
      WEEK,
      [entry({ start: '2026-10-06T08:00:00', end: '2026-10-06T16:00:00' })],
      30,
    )
    const typed = blank().map((r) =>
      r.day === '2026-10-07' ? { ...r, start: '9a', end: '5p' } : r,
    )

    const first = applySuggestions(saved, [shift()], 30)
    const second = applySuggestions(typed, [shift({ date: '2026-10-07' })], 30)

    expect(first).toMatchObject({ applied: 0, skipped: 1 })
    expect(first.rows.find((r) => r.day === '2026-10-06')!.start).toBe('8a')
    expect(second).toMatchObject({ applied: 0, skipped: 1 })
    expect(second.rows.find((r) => r.day === '2026-10-07')!.start).toBe('9a')
  })

  it('gives a second shift on the same free day its own row', () => {
    const result = applySuggestions(
      blank(),
      [shift({ start: '07:00', end: '11:00' }), shift({ start: '13:00', end: '17:00' })],
      30,
    )

    expect(result.rows.filter((r) => r.day === '2026-10-06')).toHaveLength(2)
    expect(result.applied).toBe(2)
  })

  it('uses the facility default break when the sheet shows none, and skips a date outside the week', () => {
    const result = applySuggestions(
      blank(),
      [shift({ breakMinutes: null }), shift({ date: '2026-10-20' })],
      30,
    )

    expect(result.rows.find((r) => r.day === '2026-10-06')!.breakMinutes).toBe('30')
    expect(result.skipped).toBe(1)
  })

  it('marks the flagged fields, and start, end and break when the whole row is low confidence', () => {
    expect(uncertainFields(shift({ uncertainFields: ['unit'] }))).toEqual(['unit'])
    expect(uncertainFields(shift({ confidence: 0.5 }))).toEqual(['start', 'end', 'break'])
    expect(uncertainFields(shift({ confidence: 0.5, uncertainFields: ['end'] })).sort()).toEqual([
      'break',
      'end',
      'start',
    ])
  })

  it('clears the doubt on a field once the person types in it', () => {
    const { rows } = applySuggestions(blank(), [shift({ confidence: 0.5 })], 30)
    const row = rows.find((r) => r.suggested)!

    const edited = afterEdit(row, { end: '7p' })

    expect(edited.end).toBe('7p')
    expect(edited.uncertain).toEqual(['start', 'break'])
    expect(edited.suggested).toBe(true)
  })
})
