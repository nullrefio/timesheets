import { afterEach, describe, expect, it, vi } from 'vitest'
import {
  elapsed,
  formatDistance,
  locationLabel,
  punchKindLabel,
  readPosition,
  utcMs,
} from './clock'

describe('elapsed', () => {
  it('counts hours, minutes and seconds', () => {
    expect(elapsed(0)).toBe('0:00:00')
    expect(elapsed(65_000)).toBe('0:01:05')
    expect(elapsed(3_725_000)).toBe('1:02:05')
    expect(elapsed(26 * 3600 * 1000)).toBe('26:00:00')
  })

  it('never shows a negative span', () => {
    expect(elapsed(-5000)).toBe('0:00:00')
  })
})

describe('utcMs', () => {
  it('reads an API wall-clock stamp as UTC, with or without the Z', () => {
    expect(utcMs('2026-10-14T12:00:00')).toBe(Date.UTC(2026, 9, 14, 12))
    expect(utcMs('2026-10-14T12:00:00Z')).toBe(Date.UTC(2026, 9, 14, 12))
  })
})

describe('locationLabel', () => {
  it('says where the punch was made', () => {
    expect(locationLabel('Inside')).toBe('At the facility')
    expect(locationLabel('Outside', 1100)).toBe('Outside the facility area (1.1 km away)')
    expect(locationLabel('Outside', 450)).toBe('Outside the facility area (450 m away)')
    expect(locationLabel('NotShared')).toBe('Location not shared')
    expect(locationLabel('NoGeofence')).toBe('Location recorded')
  })

  it('formats short and long distances', () => {
    expect(formatDistance(999)).toBe('999 m')
    expect(formatDistance(2500)).toBe('2.5 km')
  })

  it('names every kind of punch', () => {
    expect(punchKindLabel('ClockIn')).toBe('Clocked in')
    expect(punchKindLabel('BreakEnd')).toBe('Break ended')
  })
})

describe('readPosition', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('is null when the device has no geolocation', async () => {
    vi.stubGlobal('navigator', {})
    expect(await readPosition()).toBeNull()
  })

  it('is null, not an error, when the person declines', async () => {
    vi.stubGlobal('navigator', {
      geolocation: { getCurrentPosition: (_ok: unknown, fail: () => void) => fail() },
    })
    expect(await readPosition()).toBeNull()
  })

  it('returns the position rounded to six places, with the accuracy in whole meters', async () => {
    vi.stubGlobal('navigator', {
      geolocation: {
        getCurrentPosition: (ok: (p: unknown) => void) =>
          ok({ coords: { latitude: 41.87810049, longitude: -87.6298, accuracy: 12.6 } }),
      },
    })
    expect(await readPosition()).toEqual({
      latitude: 41.8781,
      longitude: -87.6298,
      accuracyMeters: 13,
    })
  })
})
