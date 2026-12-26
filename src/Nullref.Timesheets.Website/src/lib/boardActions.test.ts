import { describe, expect, it } from 'vitest'
import type { TimesheetBoard, TimesheetListItem, TimesheetPage } from './api'
import { actionsFor, legalDrops, successMessage, withDecision, withStatus } from './boardActions'

const item = (status: TimesheetListItem['status'], id = 't1'): TimesheetListItem =>
  ({
    timesheetId: id,
    status,
    clinicianName: 'Priya Nair',
    facilityName: 'Lakeside Medical',
  }) as TimesheetListItem

const staff = { canApprove: true, canRemind: true }

describe('actionsFor', () => {
  it('offers decide and remind on a waiting timesheet', () => {
    expect(actionsFor(item('Submitted'), staff)).toEqual(['approve', 'reject', 'remind'])
  })
  it('follows the role', () => {
    expect(actionsFor(item('Submitted'), { canApprove: false, canRemind: true })).toEqual([
      'remind',
    ])
    expect(actionsFor(item('Submitted'), { canApprove: true, canRemind: false })).toEqual([
      'approve',
      'reject',
    ])
    expect(actionsFor(item('Submitted'), { canApprove: false, canRemind: false })).toEqual([])
  })
  it('offers nothing once the timesheet is not waiting', () => {
    for (const s of ['Draft', 'Rejected', 'Approved', 'Invoiced'] as const)
      expect(actionsFor(item(s), staff)).toEqual([])
  })
})

describe('legalDrops', () => {
  it('lets only a waiting timesheet move, to a decision', () => {
    expect(legalDrops(item('Submitted'), staff)).toEqual(['Approved', 'Rejected'])
    expect(legalDrops(item('Approved'), staff)).toEqual([])
    expect(legalDrops(item('Draft'), staff)).toEqual([])
  })
  it('needs the approve permission', () => {
    expect(legalDrops(item('Submitted'), { canApprove: false, canRemind: true })).toEqual([])
  })
})

describe('withStatus', () => {
  it('changes one card and leaves the rest alone', () => {
    const list = [item('Submitted', 'a'), item('Submitted', 'b')]
    const next = withStatus(list, 'a', 'Approved')
    expect(next.map((t) => t.status)).toEqual(['Approved', 'Submitted'])
    expect(list[0].status).toBe('Submitted')
  })
})

describe('successMessage', () => {
  it('names the person or the facility', () => {
    expect(successMessage('approve', item('Submitted'))).toContain('Priya Nair')
    expect(successMessage('remind', item('Submitted'))).toContain('Lakeside Medical')
  })
})

describe('withDecision', () => {
  const card = { ...item('Submitted'), totalPaidMinutes: 600, billAmount: 100 } as TimesheetListItem

  it('changes the status of the card on a page of the list', () => {
    const page = { items: [card, item('Draft', 't2')], totalItems: 2 } as TimesheetPage
    const next = withDecision(page, card, 'Approved')
    expect(next.items.map((t) => t.status)).toEqual(['Approved', 'Draft'])
  })

  it('moves the card, its count, hours and amount to the new column of the board', () => {
    const board = {
      pageSize: 25,
      columns: [
        { status: 'Submitted', count: 4, totalPaidMinutes: 2400, billTotal: 400, items: [card] },
        { status: 'Approved', count: 10, totalPaidMinutes: 6000, billTotal: 1000, items: [] },
      ],
    } as unknown as TimesheetBoard
    const next = withDecision(board, card, 'Approved')
    const [from, to] = next.columns
    expect([from.count, from.totalPaidMinutes, from.billTotal, from.items.length]).toEqual([
      3, 1800, 300, 0,
    ])
    expect([to.count, to.totalPaidMinutes, to.billTotal]).toEqual([11, 6600, 1100])
    expect(to.items[0]).toMatchObject({ timesheetId: 't1', status: 'Approved' })
  })

  it('leaves a withheld bill total alone and anything it does not know untouched', () => {
    const board = {
      columns: [
        { status: 'Submitted', count: 1, totalPaidMinutes: 600, billTotal: null, items: [card] },
      ],
    } as unknown as TimesheetBoard
    expect(withDecision(board, card, 'Approved').columns[0].billTotal).toBeNull()
    expect(withDecision('other', card, 'Approved')).toBe('other')
  })

  it('does nothing to a board that does not hold the card', () => {
    const board = {
      columns: [{ status: 'Submitted', count: 40, totalPaidMinutes: 0, billTotal: 0, items: [] }],
    } as unknown as TimesheetBoard
    expect(withDecision(board, card, 'Approved')).toBe(board)
  })
})
