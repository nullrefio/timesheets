import { ChartTable } from './ChartTable'
import { Legend } from './Legend'
import { share } from './scale'
import type { ChartSeries } from './types'

export interface Segment extends ChartSeries {
  value: number
}

/** One horizontal bar split into proportional segments (pipeline by status, pay by worker type). */
export function SegmentedBar({
  segments,
  name,
  format = (v) => String(v),
  showLegend = true,
}: {
  segments: Segment[]
  /** Accessible name and table caption, e.g. "Timesheets by status". */
  name: string
  format?: (value: number) => string
  showLegend?: boolean
}) {
  const total = segments.reduce((sum, s) => sum + (s.value > 0 ? s.value : 0), 0)
  const summary = `${name}: ${segments.map((s) => `${s.label} ${format(s.value)}`).join(', ')}`
  return (
    <figure className="chart chart-segbar">
      <div role="img" aria-label={summary}>
        <div className="segbar" aria-hidden="true">
          {segments.map((s) => {
            const pct = share(s.value, total)
            return pct > 0 ? (
              <span key={s.key} style={{ width: `${pct}%`, background: s.color }} />
            ) : null
          })}
        </div>
      </div>
      {showLegend && <Legend series={segments} />}
      <ChartTable
        caption={name}
        columns={['Segment', 'Value']}
        rows={segments.map((s) => ({ label: s.label, cells: [format(s.value)] }))}
      />
    </figure>
  )
}
