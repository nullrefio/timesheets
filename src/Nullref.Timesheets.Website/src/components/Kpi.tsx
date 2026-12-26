import type { ReactNode } from 'react'

/** One headline number with a label and a line of context. */
export function Kpi({ label, value, note }: { label: string; value: ReactNode; note?: ReactNode }) {
  return (
    <div className="kpi">
      <dt>{label}</dt>
      <dd className="kpi-value">{value}</dd>
      {note && <dd className="kpi-note">{note}</dd>}
    </div>
  )
}
