import { describe, expect, it } from 'vitest'
import type {
  TimesheetBoard,
  TimesheetBoardColumn,
  TimesheetListItem,
  TimesheetStatus,
} from './api'
import { buildColumns, daysSince, initials, totals, waitingDays } from './board'

function sheet(over: Partial<TimesheetListItem> = {}): TimesheetListItem {
  return {
    timesheetId: 't',
    assignmentId: 'a',
    clinicianId: 'c',
    clinicianName: 'Casey Nurse',
    facilityId: 'f',
    facilityName: 'Lakeside',
    weekStart: '2026-10-19',
    weekEnd: '2026-10-25',
    status: 'Draft',
    totalPaidMinutes: 480,
    expenseTotal: 0,
    pendingCorrectionCount: 0,
    workerType: 'W2',
    assignmentTitle: 'Locum RN',
    overtimeMinutes: 0,
    submissionCount: 0,
    approverAttestationRequired: false,
    ...over,
  } as TimesheetListItem
}

describe('initials', () => {
  it('uses first and last name', () => expect(initials('Casey Marie Nurse')).toBe('CN'))
  it('handles one name and none', () => {
    expect(initials('Casey')).toBe('C')
    expect(initials('  ')).toBe('?')
  })
})

describe('waitingDays', () => {
  it('counts calendar days between the submit date and today', () =>
    expect(daysSince('2026-10-10T09:00:00', '2026-10-26')).toBe(16))
  it('flags only submitted timesheets waiting more than 7 days', () => {
    const base = { status: 'Submitted' as const }
    expect(
      waitingDays(sheet({ ...base, submittedUtc: '2026-10-19T10:00:00' }), '2026-10-26'),
    ).toBeNull()
    expect(waitingDays(sheet({ ...base, submittedUtc: '2026-10-18T10:00:00' }), '2026-10-26')).toBe(
      8,
    )
    expect(
      waitingDays(sheet({ status: 'Approved', submittedUtc: '2026-10-01T10:00:00' }), '2026-10-26'),
    ).toBeNull()
  })
})

function column(
  status: TimesheetStatus,
  items: TimesheetListItem[],
  over: Partial<TimesheetBoardColumn> = {},
): TimesheetBoardColumn {
  return {
    status,
    count: items.length,
    totalPaidMinutes: items.reduce((n, t) => n + t.totalPaidMinutes, 0),
    billTotal: 0,
    items,
    ...over,
  } as TimesheetBoardColumn
}

function board(...columns: TimesheetBoardColumn[]): TimesheetBoard {
  return { pageSize: 25, columns } as TimesheetBoard
}

describe('buildColumns', () => {
  it('always returns the five columns in order, empty when the server sends none', () => {
    const cols = buildColumns(board())
    expect(cols.map((c) => c.status)).toEqual([
      'Draft',
      'Submitted',
      'Rejected',
      'Approved',
      'Invoiced',
    ])
    expect(cols.every((c) => c.fill === 0 && c.items.length === 0 && c.hidden === 0)).toBe(true)
  })

  it('takes the header numbers from the server, not from the cards on screen', () => {
    const shown = [sheet({ timesheetId: '1', status: 'Approved' })]
    const cols = buildColumns(
      board(
        column('Approved', shown, { count: 140, totalPaidMinutes: 67_200, billTotal: 12_345.5 }),
      ),
    )
    const approved = cols.find((c) => c.status === 'Approved')!
    expect(approved.count).toBe(140)
    expect(approved.hidden).toBe(139)
    expect(approved.minutes).toBe(67_200)
    expect(approved.amount).toBe(12_345.5)
    expect(approved.hasAmount).toBe(true)
    expect(cols.find((c) => c.status === 'Draft')!.hasAmount).toBe(false)
  })

  it('adds the pages loaded with "Load more" after the first, without repeating a card', () => {
    const first = [sheet({ timesheetId: '1', status: 'Approved' })]
    const more = [
      sheet({ timesheetId: '1', status: 'Approved' }),
      sheet({ timesheetId: '2', status: 'Approved' }),
    ]
    const cols = buildColumns(board(column('Approved', first, { count: 3 })), { Approved: more })
    const approved = cols.find((c) => c.status === 'Approved')!
    expect(approved.items.map((t) => t.timesheetId)).toEqual(['1', '2'])
    expect(approved.hidden).toBe(1)
  })

  it('scales the fill bar to the largest column by count', () => {
    const cols = buildColumns(
      board(
        column('Draft', [], { count: 5 }),
        column('Submitted', [], { count: 20 }),
        column('Approved', [], { count: 0 }),
      ),
    )
    expect(cols.find((c) => c.status === 'Submitted')!.fill).toBe(1)
    expect(cols.find((c) => c.status === 'Draft')!.fill).toBe(0.25)
  })

  it('shows no amount for a role the server withheld bill totals from', () => {
    const cols = buildColumns(board(column('Approved', [sheet()], { billTotal: null })))
    expect(cols.find((c) => c.status === 'Approved')!.hasAmount).toBe(false)
  })
})

describe('totals', () => {
  it('adds up the whole board, not the loaded cards', () => {
    const cols = buildColumns(
      board(
        column('Approved', [], { count: 100, totalPaidMinutes: 6000, billTotal: 10.5 }),
        column('Draft', [], { count: 20, totalPaidMinutes: 30, billTotal: 0 }),
      ),
    )
    expect(totals(cols)).toEqual({ count: 120, minutes: 6030, amount: 10.5 })
  })
})
