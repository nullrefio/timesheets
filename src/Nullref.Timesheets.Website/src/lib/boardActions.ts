import type { TimesheetBoard, TimesheetListItem, TimesheetPage, TimesheetStatus } from './api'

/** What the signed-in role may do from the board. The API stays the authority; this only hides what would be refused. */
export interface BoardCaps {
  canApprove: boolean
  canRemind: boolean
}

export type BoardAction = 'approve' | 'reject' | 'remind'

/** Actions on one card: a decision or a reminder, and only while the timesheet is waiting for approval. */
export function actionsFor(
  item: Pick<TimesheetListItem, 'status'>,
  caps: BoardCaps,
): BoardAction[] {
  if (item.status !== 'Submitted') return []
  const out: BoardAction[] = []
  if (caps.canApprove) out.push('approve', 'reject')
  if (caps.canRemind) out.push('remind')
  return out
}

/** Columns a card may be dropped on. Only a waiting timesheet moves, and only to a decision. */
export function legalDrops(
  item: Pick<TimesheetListItem, 'status'>,
  caps: BoardCaps,
): TimesheetStatus[] {
  if (item.status !== 'Submitted' || !caps.canApprove) return []
  return ['Approved', 'Rejected']
}

/** The list with one timesheet moved to another status (the optimistic view of a decision). */
export function withStatus(
  items: TimesheetListItem[],
  id: string,
  status: TimesheetStatus,
): TimesheetListItem[] {
  return items.map((t) => (t.timesheetId === id ? { ...t, status } : t))
}

const isPage = (data: unknown): data is TimesheetPage =>
  typeof data === 'object' && data !== null && Array.isArray((data as TimesheetPage).items)
const isBoard = (data: unknown): data is TimesheetBoard =>
  typeof data === 'object' && data !== null && Array.isArray((data as TimesheetBoard).columns)

/**
 * A cached timesheet response after one decision, for the optimistic view: a page of the list has the card's status changed; the board moves
 * the card to the top of its new column and moves its count, hours and amount with it. Anything else is returned untouched, and the refetch
 * after the decision puts the server's own numbers back.
 */
export function withDecision<T>(data: T, item: TimesheetListItem, status: TimesheetStatus): T {
  if (isPage(data)) return { ...data, items: withStatus(data.items, item.timesheetId, status) } as T
  if (!isBoard(data)) return data
  const from = data.columns.find((c) => c.status === item.status)
  if (!from?.items.some((t) => t.timesheetId === item.timesheetId)) return data
  const bill = item.billAmount ?? 0
  const columns = data.columns.map((c) => {
    if (c.status === item.status)
      return {
        ...c,
        count: c.count - 1,
        totalPaidMinutes: c.totalPaidMinutes - item.totalPaidMinutes,
        billTotal: c.billTotal == null ? c.billTotal : c.billTotal - bill,
        items: c.items.filter((t) => t.timesheetId !== item.timesheetId),
      }
    if (c.status === status)
      return {
        ...c,
        count: c.count + 1,
        totalPaidMinutes: c.totalPaidMinutes + item.totalPaidMinutes,
        billTotal: c.billTotal == null ? c.billTotal : c.billTotal + bill,
        items: [{ ...item, status }, ...c.items],
      }
    return c
  })
  return { ...data, columns } as T
}

/** Words for the toast after a successful action. */
export function successMessage(action: BoardAction, item: TimesheetListItem): string {
  switch (action) {
    case 'approve':
      return `Approved ${item.clinicianName}'s week.`
    case 'reject':
      return `Rejected ${item.clinicianName}'s week. It goes back to them.`
    case 'remind':
      return `Reminder sent to the approvers at ${item.facilityName}.`
  }
}
