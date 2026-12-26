import type { InvoiceListItem, PaymentMethod, ReportWeek } from './api'
import { sumMoney } from './format'
import type { PairDatum } from '../components/charts'

/** The status tabs above the invoice table. "Open" is an issued invoice that has not been paid. */
export type InvoiceTab = 'all' | 'draft' | 'open' | 'paid' | 'void'

export const INVOICE_TABS: { value: InvoiceTab; label: string }[] = [
  { value: 'all', label: 'All' },
  { value: 'draft', label: 'Draft' },
  { value: 'open', label: 'Open' },
  { value: 'paid', label: 'Paid' },
  { value: 'void', label: 'Void' },
]

const STATUS_OF: Record<InvoiceTab, InvoiceListItem['status'] | undefined> = {
  all: undefined,
  draft: 'Draft',
  open: 'Issued',
  paid: 'Paid',
  void: 'Void',
}

/** The status the API filters on for a tab, or undefined for "All". */
export function tabStatus(tab: InvoiceTab): InvoiceListItem['status'] | undefined {
  return STATUS_OF[tab]
}

/** An issued invoice whose due date has passed. Paid, void and draft invoices are never overdue. */
export function isOverdue(
  item: Pick<InvoiceListItem, 'status' | 'dueDate'>,
  todayIso: string,
): boolean {
  return item.status === 'Issued' && !!item.dueDate && item.dueDate < todayIso
}

/** Whole days an issued invoice is past due (0 when it is not). */
export function daysOverdue(
  item: Pick<InvoiceListItem, 'status' | 'dueDate'>,
  todayIso: string,
): number {
  if (!isOverdue(item, todayIso)) return 0
  const day = (iso: string) =>
    Date.UTC(+iso.slice(0, 4), +iso.slice(5, 7) - 1, +iso.slice(8, 10)) / 86_400_000
  return Math.round(day(todayIso) - day(item.dueDate as string))
}

/** Gross margin as a whole-percent label for one week (`31%`), or undefined when billed or pay is unknown or zero. */
export function marginNote(
  billed: number | null | undefined,
  pay: number | null | undefined,
): string | undefined {
  if (billed === null || billed === undefined || pay === null || pay === undefined || billed <= 0)
    return undefined
  return `${Math.round(((billed - pay) / billed) * 100)}%`
}

/**
 * Billed vs pay by week for the bar pairs, or null when either side is hidden from this role (a week with no
 * figure at all is not the same as a week with zero).
 */
export function weekPairs(weeks: ReportWeek[], label: (iso: string) => string): PairDatum[] | null {
  if (weeks.some((w) => w.billedAmount == null || w.payAmount == null)) return null
  return weeks.map((w) => ({
    label: label(w.weekStart),
    a: w.billedAmount ?? 0,
    b: w.payAmount ?? 0,
    note: marginNote(w.billedAmount, w.payAmount),
  }))
}

export function totalOf(values: (number | null | undefined)[]): number {
  return sumMoney(values.map((v) => v ?? 0))
}

/** How a facility can pay, as the record-payment form lists them. */
export const PAYMENT_METHODS: { value: PaymentMethod; label: string }[] = [
  { value: 'Check', label: 'Check' },
  { value: 'Ach', label: 'ACH' },
  { value: 'Wire', label: 'Wire' },
  { value: 'Card', label: 'Card' },
  { value: 'Other', label: 'Other' },
]
