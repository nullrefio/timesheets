/** The overview's period switch: a number of weeks, or the weeks since 1 January. */
export type Period = '4' | '12' | 'ytd'

export const PERIODS: { value: Period; label: string }[] = [
  { value: '4', label: '4 weeks' },
  { value: '12', label: '12 weeks' },
  { value: 'ytd', label: 'Year to date' },
]

const MAX_WEEKS = 104

export function parsePeriod(value: string | null): Period {
  return value === '4' || value === 'ytd' ? value : '12'
}

function utc(iso: string): number {
  const [y, m, d] = iso.slice(0, 10).split('-').map(Number)
  return Date.UTC(y, m - 1, d)
}

/** The Monday on or before a calendar date, as epoch days. */
function mondayDay(iso: string): number {
  const t = utc(iso)
  const dow = new Date(t).getUTCDay() // 0 = Sunday
  return Math.floor(t / 86_400_000) - ((dow + 6) % 7)
}

/**
 * How many weeks to ask the summary API for. Year to date runs from the week holding 1 January to the current week, so on
 * the first Monday of the year it is 1 or 2, never 0.
 */
export function weeksForPeriod(period: Period, todayIso: string): number {
  if (period !== 'ytd') return Number(period)
  const jan1 = `${todayIso.slice(0, 4)}-01-01`
  const weeks = (mondayDay(todayIso) - mondayDay(jan1)) / 7 + 1
  return Math.min(MAX_WEEKS, Math.max(1, weeks))
}
