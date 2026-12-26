import type { ReportCashBucket, ReportMarginRow } from './api'
import { sumMoney } from './format'

export type MarginView = 'facility' | 'clinician' | 'manager'

/** Where a margin row leads: the timesheets board narrowed to that facility, clinician or account manager. Null for "Unassigned". */
export function marginLink(view: MarginView, row: ReportMarginRow): string | null {
  if (!row.id) return null
  const who = encodeURIComponent(row.name)
  if (view === 'facility') return `/timesheets?facilityId=${row.id}`
  if (view === 'clinician') return `/timesheets?clinicianId=${row.id}&for=${who}`
  return `/timesheets?accountManagerId=${row.id}&for=${who}`
}

/** What is expected to arrive in a forecast bucket: open invoices, approved time and weighted submitted time. */
export function expectedIn(bucket: ReportCashBucket): number {
  return sumMoney([bucket.openInvoices, bucket.approvedNotInvoiced, bucket.submittedWeighted])
}

/** A trend with its gaps filled from the week before, so a week with nothing approved does not read as zero days. */
export function fillGaps(values: (number | null | undefined)[]): number[] {
  const first = values.find((v) => v !== null && v !== undefined)
  if (first === undefined || first === null) return []
  let last = first
  return values.map((v) => (last = v ?? last))
}
