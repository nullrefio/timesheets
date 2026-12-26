import { humanize } from '../lib/format'

export type Tone = 'neutral' | 'info' | 'success' | 'warning' | 'danger'

/**
 * The one place a status gets its words and colour (standards.md §26). Statuses are compared as the enum names the API
 * sends. Meaning is never colour alone: the text is always there, and a symbol precedes it.
 */
const TONES: Record<string, Tone> = {
  // timesheet
  Draft: 'neutral',
  Submitted: 'info',
  Approved: 'success',
  Rejected: 'danger',
  Invoiced: 'success', // tinted purple in index.css; the tone is the fallback
  // correction
  Pending: 'warning',
  // invoice
  Issued: 'info',
  Paid: 'success',
  Void: 'danger',
  // payroll
  Exported: 'success',
  // account
  Invited: 'info',
  Locked: 'warning',
  Deactivated: 'neutral',
  // assignment
  Active: 'success',
  Completed: 'neutral',
  Cancelled: 'danger',
}

const SYMBOLS: Record<Tone, string> = {
  neutral: '○',
  info: '◔',
  success: '✓',
  warning: '!',
  danger: '✕',
}

function toneFor(status: string): Tone {
  return TONES[status] ?? 'neutral'
}

export function StatusBadge({ status }: { status: string }) {
  const tone = toneFor(status)
  return (
    <span className={`badge badge-${tone}`} data-status={status}>
      <span aria-hidden="true">{SYMBOLS[tone]}</span> {humanize(status)}
    </span>
  )
}
