import type { ClockPunch, SaveClockPunch } from './api'

/** What the browser reported, or nothing when the clinician did not allow it or the device has no position. */
export type Position = Pick<SaveClockPunch, 'latitude' | 'longitude' | 'accuracyMeters'>

/** An API UTC wall-clock stamp (`2026-10-14T12:00:00`) as a moment. */
export function utcMs(utc: string): number {
  return Date.parse(utc.endsWith('Z') ? utc : `${utc}Z`)
}

/** `1:05:09` for a span in milliseconds. A negative span (the clocks differ a little) counts as zero. */
export function elapsed(ms: number): string {
  const total = Math.max(0, Math.floor(ms / 1000))
  const h = Math.floor(total / 3600)
  const m = Math.floor((total % 3600) / 60)
  const s = total % 60
  return `${h}:${String(m).padStart(2, '0')}:${String(s).padStart(2, '0')}`
}

/**
 * Asks the browser for a position once. Resolves to null instead of rejecting: refusing, a timeout and a device with no position all mean the same
 * thing here, that the punch is recorded as "location not shared".
 */
export function readPosition(timeoutMs = 8000): Promise<Position | null> {
  if (typeof navigator === 'undefined' || !navigator.geolocation) return Promise.resolve(null)
  return new Promise((resolve) => {
    navigator.geolocation.getCurrentPosition(
      (p) =>
        resolve({
          latitude: round6(p.coords.latitude),
          longitude: round6(p.coords.longitude),
          accuracyMeters: Number.isFinite(p.coords.accuracy) ? Math.round(p.coords.accuracy) : null,
        }),
      () => resolve(null),
      { enableHighAccuracy: true, timeout: timeoutMs, maximumAge: 30_000 },
    )
  })
}

const round6 = (n: number) => Math.round(n * 1e6) / 1e6

/** Where a punch was made, in words. */
export function locationLabel(
  status: ClockPunch['locationStatus'],
  distanceMeters?: number | null,
) {
  switch (status) {
    case 'Inside':
      return 'At the facility'
    case 'Outside':
      return distanceMeters != null
        ? `Outside the facility area (${formatDistance(distanceMeters)} away)`
        : 'Outside the facility area'
    case 'NotShared':
      return 'Location not shared'
    case 'NoGeofence':
      return 'Location recorded'
    default:
      return 'Location unknown'
  }
}

export function formatDistance(meters: number): string {
  return meters >= 1000 ? `${(meters / 1000).toFixed(1)} km` : `${meters} m`
}

const KIND_LABEL: Record<ClockPunch['kind'], string> = {
  Unknown: 'Punch',
  ClockIn: 'Clocked in',
  ClockOut: 'Clocked out',
  BreakStart: 'Break started',
  BreakEnd: 'Break ended',
}

export const punchKindLabel = (kind: ClockPunch['kind']) => KIND_LABEL[kind]
