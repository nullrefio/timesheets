import { describe, expect, it } from 'vitest'
import { changeText, entityPath } from './audit'

describe('entityPath', () => {
  it('points at the page that shows the record', () => {
    expect(entityPath('Timesheet', 't1')).toBe('/timesheets/t1')
    expect(entityPath('Invoice', 'i1')).toBe('/invoices/i1')
    expect(entityPath('PayrollBatch', 'p1')).toBe('/payroll/p1')
    expect(entityPath('Assignment', 'a1')).toBe('/assignments?select=a1')
  })

  it('has no page for a rate card, a user or a facility', () => {
    expect(entityPath('RateCard', 'r1')).toBeNull()
    expect(entityPath('User', 'u1')).toBeNull()
    expect(entityPath('Facility', 'f1')).toBeNull()
  })
})

describe('changeText', () => {
  it('words a change, with (none) for a missing side', () => {
    expect(changeText({ field: 'Rate', before: '70.00', after: '72.50' })).toBe(
      'Rate: 70.00 to 72.50',
    )
    expect(changeText({ field: 'Name', before: null, after: 'New' })).toBe('Name: (none) to New')
    expect(changeText({ field: 'Name', before: 'Old', after: null })).toBe('Name: Old to (none)')
  })
})
