import { Link } from 'react-router-dom'
import type { TimesheetListItem } from '../lib/api'
import { formatHours, formatMoney, formatWeek } from '../lib/format'
import { useAuth } from '../auth/auth'
import { FlagBadge } from './FlagBadge'
import { StatusBadge } from './StatusBadge'
import { SortHeader } from './SortHeader'
import { EmptyState } from './ui'

/** Pass `sortable` and `onSort` for a list the server sorts; without them the headings are plain text. */
export function TimesheetList({
  items,
  empty,
  order,
  sortable,
  onSort,
  selection,
}: {
  items: TimesheetListItem[]
  empty: string
  order?: string | null
  sortable?: readonly string[]
  onSort?: (field: string) => void
  /** Adds a checkbox column. The caller owns which ids are ticked. */
  selection?: {
    selected: ReadonlySet<string>
    onToggle: (id: string) => void
    onToggleAll: (ids: string[]) => void
  }
}) {
  const { can } = useAuth()
  const showFlags = can('TimesheetView', 'TimesheetApprove')
  const head = (field: string, label: string, numeric?: boolean) =>
    onSort ? (
      <SortHeader field={field} order={order} sortable={sortable} onSort={onSort} numeric={numeric}>
        {label}
      </SortHeader>
    ) : (
      <th className={numeric ? 'num' : undefined}>{label}</th>
    )
  if (items.length === 0) return <EmptyState>{empty}</EmptyState>
  return (
    <div className="table-wrap">
      <table>
        <thead>
          <tr>
            {selection && (
              <th className="select-cell">
                <input
                  className="select-box"
                  type="checkbox"
                  aria-label="Select all on this page"
                  checked={items.every((t) => selection.selected.has(t.timesheetId))}
                  onChange={() => selection.onToggleAll(items.map((t) => t.timesheetId))}
                />
              </th>
            )}
            {head('weekStart', 'Week')}
            {head('clinicianName', 'Clinician')}
            {head('facilityName', 'Facility')}
            {head('status', 'Status')}
            {head('totalPaidMinutes', 'Hours', true)}
            <th className="num">Expenses</th>
            <th>Corrections</th>
            {showFlags && <th>Flags</th>}
          </tr>
        </thead>
        <tbody>
          {items.map((t) => (
            <tr key={t.timesheetId}>
              {selection && (
                <td className="select-cell">
                  <input
                    className="select-box"
                    type="checkbox"
                    aria-label={`Select ${t.clinicianName}, ${formatWeek(t.weekStart, t.weekEnd)}`}
                    checked={selection.selected.has(t.timesheetId)}
                    onChange={() => selection.onToggle(t.timesheetId)}
                  />
                </td>
              )}
              <td>
                <Link to={`/timesheets/${t.timesheetId}`}>
                  {formatWeek(t.weekStart, t.weekEnd)}
                </Link>
              </td>
              <td>{t.clinicianName}</td>
              <td>{t.facilityName}</td>
              <td>
                <StatusBadge status={t.status} />
              </td>
              <td className="num">{formatHours(t.totalPaidMinutes)}</td>
              <td className="num">{formatMoney(t.expenseTotal)}</td>
              <td>{t.pendingCorrectionCount > 0 ? `${t.pendingCorrectionCount} pending` : ''}</td>
              {showFlags && (
                <td>
                  <FlagBadge count={t.openFlagCount} severity={t.topFlagSeverity} />
                </td>
              )}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
