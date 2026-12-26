/** Pure scaling and formatting maths for the chart primitives. No DOM, no React. */

/** Largest finite, non-negative value; 0 for an empty list or one with no usable numbers. */
export function maxOf(values: readonly number[]): number {
  let max = 0
  for (const v of values) if (Number.isFinite(v) && v > max) max = v
  return max
}

/** Rounds a step up to 1, 2, 2.5, 5 or 10 times a power of ten. */
function niceStep(rough: number): number {
  const exp = Math.floor(Math.log10(rough))
  const base = 10 ** exp
  const f = rough / base
  const nice = f <= 1 ? 1 : f <= 2 ? 2 : f <= 2.5 ? 2.5 : f <= 5 ? 5 : 10
  return nice * base
}

export interface Ticks {
  /** The axis maximum: the last tick, always >= the data maximum. */
  max: number
  ticks: number[]
}

/**
 * Evenly spaced "nice" ticks from 0 to just above `dataMax`. `count` is the target number of intervals.
 * An all-zero or empty series still gets an axis (0 and 1) so the chart can draw an empty plot.
 */
export function niceTicks(dataMax: number, count = 4): Ticks {
  if (!Number.isFinite(dataMax) || dataMax <= 0) return { max: 1, ticks: [0, 1] }
  const step = niceStep(dataMax / Math.max(1, count))
  const n = Math.ceil(dataMax / step - 1e-9)
  const ticks: number[] = []
  for (let i = 0; i <= n; i++) ticks.push(roundTo(i * step, 10))
  return { max: ticks[ticks.length - 1]!, ticks }
}

function roundTo(value: number, digits: number): number {
  const f = 10 ** digits
  return Math.round(value * f) / f
}

/** Maps a value on 0..max to 0..size, clamped. A zero or negative max maps everything to 0. */
export function scaleLinear(value: number, max: number, size: number): number {
  if (!Number.isFinite(value) || !(max > 0) || value <= 0) return 0
  return Math.min(size, (value / max) * size)
}

/** 1234 -> "1.2k", 1500000 -> "1.5M"; small numbers keep their digits. */
export function formatCompact(value: number): string {
  if (!Number.isFinite(value)) return ''
  const abs = Math.abs(value)
  const sign = value < 0 ? '-' : ''
  if (abs >= 1_000_000) return `${sign}${trim(abs / 1_000_000)}M`
  if (abs >= 1_000) return `${sign}${trim(abs / 1_000)}k`
  return `${sign}${trim(abs)}`
}

function trim(n: number): string {
  return n >= 100 ? n.toFixed(0) : n.toFixed(1).replace(/\.0$/, '')
}

/** Compact US dollars for axis labels and bar notes: "$1.2k". */
export function formatCompactMoney(value: number): string {
  const text = formatCompact(value)
  return text.startsWith('-') ? `-$${text.slice(1)}` : `$${text}`
}

/** Minutes as whole-ish hours for axes: 90 -> "1.5". */
export function minutesToHours(minutes: number): number {
  return minutes / 60
}

/** Share of the whole as a percentage 0..100; 0 when the whole is 0. */
export function share(part: number, whole: number): number {
  if (!(whole > 0) || !(part > 0)) return 0
  return Math.min(100, (part / whole) * 100)
}

/** Every n-th index to keep at most `max` labels on a category axis. */
export function labelStride(count: number, max: number): number {
  return count <= max ? 1 : Math.ceil(count / max)
}
