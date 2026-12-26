import type { AuditChange, AuditEntityKind, AuditSource } from './api'

export const ENTITY_KIND_LABEL: Record<AuditEntityKind, string> = {
  Unknown: 'Unknown',
  Timesheet: 'Timesheet',
  Invoice: 'Invoice',
  Assignment: 'Assignment',
  RateCard: 'Rate card',
  PayrollBatch: 'Payroll batch',
  User: 'User',
  Facility: 'Facility',
}

/** The kinds the Audit page offers as a filter, in the order a person would look for them. */
export const ENTITY_KIND_FILTERS: AuditEntityKind[] = [
  'Timesheet',
  'Invoice',
  'Assignment',
  'RateCard',
  'PayrollBatch',
  'User',
  'Facility',
]

export const SOURCE_LABEL: Record<AuditSource, string> = {
  Unknown: 'Unknown',
  Approval: 'Approval',
  Attestation: 'Signature',
  RuleChange: 'Overtime rule',
  Payment: 'Payment',
  Change: 'Change',
}

export const SOURCE_FILTERS: AuditSource[] = [
  'Approval',
  'Attestation',
  'RuleChange',
  'Payment',
  'Change',
]

/** Where to see the thing an entry is about, or null when no page shows it on its own. */
export function entityPath(kind: AuditEntityKind, id: string): string | null {
  switch (kind) {
    case 'Timesheet':
      return `/timesheets/${id}`
    case 'Invoice':
      return `/invoices/${id}`
    case 'PayrollBatch':
      return `/payroll/${id}`
    case 'Assignment':
      return `/assignments?select=${id}`
    default:
      return null
  }
}

/** "70.00 to 72.50", "(none) to 72.50" or "70.00 to (none)": one change in a sentence. */
export function changeText(change: AuditChange): string {
  const was = change.before ?? '(none)'
  const now = change.after ?? '(none)'
  return `${change.field}: ${was} to ${now}`
}
