import { describe, expect, it } from 'vitest'
import { expectedIn, fillGaps, marginLink } from './overview'

const row = (id: string | null, name: string) => ({
  id,
  name,
  billedAmount: 0,
  payAmount: 0,
  marginAmount: 0,
  weeklyMargin: [],
})

describe('marginLink', () => {
  it('narrows the board to the facility, clinician or account manager', () => {
    expect(marginLink('facility', row('f1', 'Lakeside'))).toBe('/timesheets?facilityId=f1')
    expect(marginLink('clinician', row('c1', 'Casey Nurse'))).toBe(
      '/timesheets?clinicianId=c1&for=Casey%20Nurse',
    )
    expect(marginLink('manager', row('u1', 'Avery Accounts'))).toBe(
      '/timesheets?accountManagerId=u1&for=Avery%20Accounts',
    )
  })

  it('has no link for work nobody owns yet', () => {
    expect(marginLink('manager', row(null, 'Unassigned'))).toBeNull()
  })
})

describe('expectedIn', () => {
  it('adds the three forecast series without floating-point drift', () => {
    expect(
      expectedIn({
        startDay: 1,
        endDay: 30,
        collected: 5,
        openInvoices: 0.1,
        approvedNotInvoiced: 0.2,
        submittedWeighted: 0.3,
      }),
    ).toBe(0.6)
  })
})

describe('fillGaps', () => {
  it('carries the last known value forward and starts from the first known one', () => {
    expect(fillGaps([null, 3, null, 5, undefined])).toEqual([3, 3, 3, 5, 5])
  })

  it('has nothing to plot when no week has a value', () => {
    expect(fillGaps([null, null])).toEqual([])
  })
})
