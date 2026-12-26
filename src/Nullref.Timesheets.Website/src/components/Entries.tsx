import type { ShiftEntry } from '../lib/api'
import { formatDateTime, formatHours, formatTime, humanize } from '../lib/format'
import { StatusBadge } from './StatusBadge'

/** Plain facts about an entry: its type, break and (if any) correction state. */
export function EntryRow({ entry, actions }: { entry: ShiftEntry; actions?: React.ReactNode }) {
  const correction =
    entry.correctionStatus !== 'NotApplicable' && entry.correctionStatus !== 'Unknown'
  return (
    <tr data-void={entry.isVoid || undefined}>
      <td>
        {formatDateTime(entry.start)} to {formatTime(entry.end)}
        {entry.note && <div className="muted">{entry.note}</div>}
        {entry.adjustmentReason && <div className="muted">Reason: {entry.adjustmentReason}</div>}
      </td>
      <td>{humanize(entry.shiftType)}</td>
      <td className="num">{entry.isVoid ? 'Void' : formatHours(entry.paidMinutes)}</td>
      <td className="num">{correction && <StatusBadge status={entry.correctionStatus} />}</td>
      <td className="num">{actions}</td>
    </tr>
  )
}

export function EntriesHeader() {
  return (
    <thead>
      <tr>
        <th>Shift</th>
        <th>Type</th>
        <th className="num">Paid</th>
        <th className="num">Correction</th>
        <th className="num">
          <span className="skip">Actions</span>
        </th>
      </tr>
    </thead>
  )
}
