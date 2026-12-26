import { AxisTicks } from './AxisTicks'
import { ChartTable } from './ChartTable'
import { Legend } from './Legend'
import { labelStride, maxOf, niceTicks, scaleLinear } from './scale'
import type { ChartSeries } from './types'

export interface PairDatum {
  label: string
  a: number
  b: number
  /** Optional note drawn above the pair, e.g. a margin percentage. */
  note?: string
}

const W = 640
const PAD = { top: 22, bottom: 26, left: 44, right: 12 }

/** Two side-by-side bars per category (billed vs pay by week), with an optional note above each pair. */
export function BarPairs({
  data,
  a,
  b,
  name,
  height = 240,
  formatValue = (v) => String(v),
  formatAxis = formatValue,
}: {
  data: PairDatum[]
  a: ChartSeries
  b: ChartSeries
  name: string
  height?: number
  formatValue?: (value: number) => string
  formatAxis?: (value: number) => string
}) {
  const plotW = W - PAD.left - PAD.right
  const plotH = height - PAD.top - PAD.bottom
  const axis = niceTicks(maxOf(data.flatMap((d) => [d.a, d.b])))
  const slot = data.length > 0 ? plotW / data.length : plotW
  const barW = Math.min((slot * 0.8) / 2, 22)
  const stride = labelStride(data.length, 13)
  const baseY = PAD.top + plotH
  const cx = (i: number) => PAD.left + slot * i + slot / 2
  const summary = `${name}: ${data.length} periods comparing ${a.label} and ${b.label}.`

  return (
    <figure className="chart">
      <div role="img" aria-label={summary}>
        <svg viewBox={`0 0 ${W} ${height}`} className="chart-svg" aria-hidden="true">
          <AxisTicks
            ticks={axis.ticks}
            max={axis.max}
            left={PAD.left}
            width={plotW}
            top={PAD.top}
            height={plotH}
            format={formatAxis}
          />
          {data.map((d, i) => {
            const ha = scaleLinear(d.a, axis.max, plotH)
            const hb = scaleLinear(d.b, axis.max, plotH)
            return (
              <g key={d.label}>
                {ha > 0 && (
                  <rect x={cx(i) - barW} y={baseY - ha} width={barW} height={ha} fill={a.color} />
                )}
                {hb > 0 && (
                  <rect x={cx(i)} y={baseY - hb} width={barW} height={hb} fill={b.color} />
                )}
                {d.note && i % stride === 0 && (
                  <text
                    x={cx(i)}
                    y={baseY - Math.max(ha, hb) - 5}
                    textAnchor="middle"
                    className="axis-label axis-note"
                  >
                    {d.note}
                  </text>
                )}
                {i % stride === 0 && (
                  <text x={cx(i)} y={height - 8} textAnchor="middle" className="axis-label">
                    {d.label}
                  </text>
                )}
              </g>
            )
          })}
        </svg>
      </div>
      <Legend series={[a, b]} />
      <ChartTable
        caption={name}
        columns={['Period', a.label, b.label, 'Note']}
        rows={data.map((d) => ({
          label: d.label,
          cells: [formatValue(d.a), formatValue(d.b), d.note ?? ''],
        }))}
      />
    </figure>
  )
}
