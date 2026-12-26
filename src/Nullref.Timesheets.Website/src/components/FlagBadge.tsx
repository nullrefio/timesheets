import type { TimesheetFlag } from '../lib/api'

type Severity = TimesheetFlag['severity']

const TONE: Record<Severity, string> = {
  Unknown: 'neutral',
  Info: 'info',
  Warning: 'warning',
  Alert: 'danger',
}
const SYMBOL: Record<Severity, string> = { Unknown: '○', Info: '◔', Warning: '!', Alert: '✕' }

/** A small count chip for lists and board cards. The words are always there; colour only reinforces them. */
export function FlagBadge({ count, severity }: { count: number; severity?: Severity | null }) {
  if (count <= 0) return null
  const level = severity ?? 'Warning'
  return (
    <span className={`badge badge-${TONE[level]}`} data-flag-severity={level}>
      <span aria-hidden="true">{SYMBOL[level]}</span> {count} {count === 1 ? 'flag' : 'flags'}
    </span>
  )
}
