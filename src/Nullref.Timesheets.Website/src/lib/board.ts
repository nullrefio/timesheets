import type { TimesheetBoard, TimesheetListItem, TimesheetStatus } from './api'
import { utcToLocalDate } from './format'

/** The board's columns, left to right. */
export const BOARD_STATUSES: TimesheetStatus[] = [
  'Draft',
  'Submitted',
  'Rejected',
  'Approved',
  'Invoiced',
]

/** A submitted timesheet older than this is flagged as waiting. */
export const WAITING_AFTER_DAYS = 7

export type WorkerTypeFilter = '' | 'W2' | 'Contractor1099'

/** Two letters for the avatar: first and last name initials. */
export function initials(name: string): string {
  const parts = name.split(/\s+/).filter(Boolean)
  if (parts.length === 0) return '?'
  const first = parts[0][0]
  const last = parts.length > 1 ? parts[parts.length - 1][0] : ''
  return (first + last).toUpperCase()
}

/** Whole days between an API local date-time (`2026-10-05T08:00:00`) and an ISO calendar date. */
export function daysSince(localDateTime: string, todayIso: string): number {
  const [y, m, d] = localDateTime.slice(0, 10).split('-').map(Number)
  const [ty, tm, td] = todayIso.slice(0, 10).split('-').map(Number)
  return Math.floor((Date.UTC(ty, tm - 1, td) - Date.UTC(y, m - 1, d)) / 86_400_000)
}

/** Days a submitted timesheet has waited, or null when it is not waiting or has not waited long enough to flag. */
export function waitingDays(t: TimesheetListItem, todayIso: string): number | null {
  if (t.status !== 'Submitted' || !t.submittedUtc) return null
  const days = daysSince(utcToLocalDate(t.submittedUtc), todayIso)
  return days > WAITING_AFTER_DAYS ? days : null
}

export interface Column {
  status: TimesheetStatus
  /** The cards loaded so far, newest week first: the board's first page plus any "Load more" pages. */
  items: TimesheetListItem[]
  /** Every timesheet in this status under the current filters (the server's count, not the cards on screen). */
  count: number
  /** Cards not loaded yet. */
  hidden: number
  /** Paid minutes across the whole column. */
  minutes: number
  /** The column's bill total, which the server leaves out for a role that may not see bill rates. */
  amount: number
  hasAmount: boolean
  /** Column size relative to the largest column, 0..1, for the header fill bar. */
  fill: number
}

/**
 * The five columns from the board response. `extra` holds the cards of any further pages the person asked for, by status. The header
 * numbers are the server's totals for the whole column, so they stay right however many cards are loaded.
 */
export function buildColumns(
  board: TimesheetBoard,
  extra: Partial<Record<TimesheetStatus, TimesheetListItem[]>> = {},
): Column[] {
  const columns = BOARD_STATUSES.map((status): Column => {
    const source = board.columns.find((c) => c.status === status)
    const seen = new Set<string>()
    const items = [...(source?.items ?? []), ...(extra[status] ?? [])].filter((t) => {
      if (seen.has(t.timesheetId)) return false
      seen.add(t.timesheetId)
      return true
    })
    const count = source?.count ?? 0
    const amount = source?.billTotal ?? 0
    return {
      status,
      items,
      count,
      hidden: Math.max(0, count - items.length),
      minutes: source?.totalPaidMinutes ?? 0,
      amount,
      hasAmount: amount > 0,
      fill: 0,
    }
  })
  const largest = Math.max(0, ...columns.map((c) => c.count))
  return columns.map((c) => ({ ...c, fill: largest === 0 ? 0 : c.count / largest }))
}

/** The line under the filters: what the whole board adds up to. */
export function totals(columns: Column[]): { count: number; minutes: number; amount: number } {
  return {
    count: columns.reduce((n, c) => n + c.count, 0),
    minutes: columns.reduce((n, c) => n + c.minutes, 0),
    amount: Math.round(columns.reduce((n, c) => n + Math.round(c.amount * 100), 0)) / 100,
  }
}
