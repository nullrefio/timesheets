import { describe, expect, it } from 'vitest'
import type { InvoiceListItem, ReportWeek } from './api'
import { daysOverdue, isOverdue, marginNote, tabStatus, totalOf, weekPairs } from './invoices'

const inv = (status: InvoiceListItem['status'], dueDate?: string) =>
  ({ status, dueDate }) as InvoiceListItem

describe('tabs', () => {
  it('asks the API for the tab status, with Open meaning issued and All meaning no filter', () => {
    expect(tabStatus('all')).toBeUndefined()
    expect(tabStatus('draft')).toBe('Draft')
    expect(tabStatus('open')).toBe('Issued')
    expect(tabStatus('paid')).toBe('Paid')
    expect(tabStatus('void')).toBe('Void')
  })
})

describe('overdue', () => {
  it('only an issued invoice past its due date', () => {
    expect(isOverdue(inv('Issued', '2026-10-01'), '2026-10-26')).toBe(true)
    expect(isOverdue(inv('Issued', '2026-10-26'), '2026-10-26')).toBe(false)
    expect(isOverdue(inv('Paid', '2026-10-01'), '2026-10-26')).toBe(false)
    expect(isOverdue(inv('Issued'), '2026-10-26')).toBe(false)
  })
  it('counts the days', () => {
    expect(daysOverdue(inv('Issued', '2026-10-16'), '2026-10-26')).toBe(10)
    expect(daysOverdue(inv('Issued', '2026-12-01'), '2026-10-26')).toBe(0)
  })
})

describe('margin', () => {
  it('is a whole percent of billed', () => {
    expect(marginNote(1000, 700)).toBe('30%')
    expect(marginNote(1000, 1100)).toBe('-10%')
  })
  it('is blank when it cannot be worked out', () => {
    expect(marginNote(null, 700)).toBeUndefined()
    expect(marginNote(1000, undefined)).toBeUndefined()
    expect(marginNote(0, 0)).toBeUndefined()
  })
})

describe('weekPairs', () => {
  const week = (billedAmount: number | null, payAmount: number | null): ReportWeek =>
    ({ weekStart: '2026-10-05', billedAmount, payAmount }) as ReportWeek
  it('pairs billed and pay with a margin note', () => {
    expect(weekPairs([week(2000, 1500)], (d) => d)).toEqual([
      { label: '2026-10-05', a: 2000, b: 1500, note: '25%' },
    ])
  })
  it('is null when this role cannot see one side', () => {
    expect(weekPairs([week(2000, null)], (d) => d)).toBeNull()
    expect(weekPairs([week(null, 1500)], (d) => d)).toBeNull()
  })
})

describe('totalOf', () => {
  it('adds money without float drift and skips unknowns', () => {
    expect(totalOf([0.1, 0.2, null, undefined])).toBe(0.3)
  })
})
