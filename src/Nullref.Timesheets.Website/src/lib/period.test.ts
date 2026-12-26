import { describe, expect, it } from 'vitest'
import { parsePeriod, weeksForPeriod } from './period'

describe('parsePeriod', () => {
  it('accepts the three choices and falls back to 12 weeks', () => {
    expect(parsePeriod('4')).toBe('4')
    expect(parsePeriod('ytd')).toBe('ytd')
    expect(parsePeriod('12')).toBe('12')
    expect(parsePeriod(null)).toBe('12')
    expect(parsePeriod('99')).toBe('12')
  })
})

describe('weeksForPeriod', () => {
  it('uses the number of weeks for the fixed periods', () => {
    expect(weeksForPeriod('4', '2026-10-26')).toBe(4)
    expect(weeksForPeriod('12', '2026-10-26')).toBe(12)
  })

  it('counts from the week holding 1 January to the current week', () => {
    // 2026-01-01 is a Thursday, in the week of Monday 2025-12-29. Monday 2026-10-26 is 43 weeks later.
    expect(weeksForPeriod('ytd', '2026-10-26')).toBe(44)
  })

  it('is at least one week in early January', () => {
    expect(weeksForPeriod('ytd', '2026-01-01')).toBe(1)
    expect(weeksForPeriod('ytd', '2026-01-05')).toBe(2)
  })

  it('handles a year starting on a Monday', () => {
    expect(weeksForPeriod('ytd', '2024-01-01')).toBe(1) // Monday
    expect(weeksForPeriod('ytd', '2024-01-08')).toBe(2)
  })
})
