import { parseOrder } from '../lib/paging'
import type { ReactNode } from 'react'

/**
 * A column heading that sorts the list when it is pressed. `sortable` is the page's own `sortableFields`, so a heading the API cannot sort
 * stays plain text.
 */
export function SortHeader({
  field,
  order,
  sortable,
  onSort,
  numeric,
  children,
}: {
  field: string
  order: string | null | undefined
  sortable: readonly string[] | undefined
  onSort: (field: string) => void
  numeric?: boolean
  children: ReactNode
}) {
  const className = numeric ? 'num' : undefined
  if (!sortable?.includes(field)) return <th className={className}>{children}</th>
  const current = parseOrder(order)
  const active = current?.field === field ? current : null
  return (
    <th
      className={className}
      scope="col"
      aria-sort={active ? (active.descending ? 'descending' : 'ascending') : 'none'}
    >
      <button type="button" className="sort-btn" onClick={() => onSort(field)}>
        {children}
        <span className="sort-mark" aria-hidden="true">
          {active ? (active.descending ? '▼' : '▲') : '↕'}
        </span>
      </button>
    </th>
  )
}
