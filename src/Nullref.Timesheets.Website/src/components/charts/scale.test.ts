import { describe, expect, it } from 'vitest'
import {
  formatCompact,
  formatCompactMoney,
  labelStride,
  maxOf,
  niceTicks,
  scaleLinear,
  share,
} from './scale'

describe('maxOf', () => {
  it('finds the largest value', () => expect(maxOf([3, 9, 4])).toBe(9))
  it('is 0 for empty, all-zero, negative and non-finite input', () => {
    expect(maxOf([])).toBe(0)
    expect(maxOf([0, 0])).toBe(0)
    expect(maxOf([-5, Number.NaN, Infinity])).toBe(0)
  })
})

describe('niceTicks', () => {
  it('covers the data maximum with round steps', () => {
    const t = niceTicks(87)
    expect(t.ticks).toEqual([0, 25, 50, 75, 100])
    expect(t.max).toBe(100)
  })
  it('handles values below one', () => {
    const t = niceTicks(0.7)
    expect(t.max).toBeGreaterThanOrEqual(0.7)
    expect(t.ticks[0]).toBe(0)
  })
  it('gives an all-zero series a usable 0..1 axis', () => {
    expect(niceTicks(0)).toEqual({ max: 1, ticks: [0, 1] })
    expect(niceTicks(Number.NaN)).toEqual({ max: 1, ticks: [0, 1] })
  })
  it('never ends below the maximum', () => {
    for (const m of [1, 3, 99, 100, 101, 4321, 1_250_000]) {
      expect(niceTicks(m).max).toBeGreaterThanOrEqual(m)
    }
  })
})

describe('scaleLinear', () => {
  it('maps proportionally', () => expect(scaleLinear(50, 100, 200)).toBe(100))
  it('clamps and tolerates a zero max', () => {
    expect(scaleLinear(500, 100, 200)).toBe(200)
    expect(scaleLinear(-1, 100, 200)).toBe(0)
    expect(scaleLinear(5, 0, 200)).toBe(0)
  })
})

describe('formatting', () => {
  it('compacts numbers', () => {
    expect(formatCompact(950)).toBe('950')
    expect(formatCompact(1200)).toBe('1.2k')
    expect(formatCompact(1_500_000)).toBe('1.5M')
    expect(formatCompact(12_000)).toBe('12k')
    expect(formatCompact(-2500)).toBe('-2.5k')
  })
  it('compacts money', () => {
    expect(formatCompactMoney(4100)).toBe('$4.1k')
    expect(formatCompactMoney(-300)).toBe('-$300')
  })
})

describe('share and labelStride', () => {
  it('computes a percentage and guards the zero whole', () => {
    expect(share(25, 100)).toBe(25)
    expect(share(5, 0)).toBe(0)
  })
  it('thins labels when there are too many', () => {
    expect(labelStride(12, 13)).toBe(1)
    expect(labelStride(52, 13)).toBe(4)
  })
})
