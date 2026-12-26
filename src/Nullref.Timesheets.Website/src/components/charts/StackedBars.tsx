import { AxisTicks } from './AxisTicks'
import { ChartTable } from './ChartTable'
import { Legend } from './Legend'
import { labelStride, maxOf, niceTicks, scaleLinear } from './scale'
import type { ChartSeries } from './types'

export interface StackedDatum {
  label: string
  /** Value per series key; a missing key counts as 0. */
  values: Record<string, number>
}

export interface LineOverlay {
  label: string
  color: string
  /** One value per datum, plotted on its own right-hand axis. */
  values: number[]
  format: (value: number) => string
}

const W = 640
const PAD = { top: 10, bottom: 26, left: 44, right: 12 }

/**
 * Stacked columns, one per datum, optionally with a line on its own axis (hours by week with billed amount).
 * Pure SVG scaled to its container; every number is repeated in a hidden table.
 */
export function StackedBars({
  data,
  series,
  name,
  height = 240,
  formatValue = (v) => String(v),
  formatAxis = formatValue,
  line,
}: {
  data: StackedDatum[]
  series: ChartSeries[]
  /** Accessible name and table caption, e.g. "Hours by week". */
  name: string
  height?: number
  formatValue?: (value: number) => string
  formatAxis?: (value: number) => string
  line?: LineOverlay
}) {
  const right = line ? 48 : PAD.right
  const plotW = W - PAD.left - right
  const plotH = height - PAD.top - PAD.bottom
  const totals = data.map((d) => series.reduce((s, x) => s + Math.max(0, d.values[x.key] ?? 0), 0))
  const axis = niceTicks(maxOf(totals))
  const lineAxis = line ? niceTicks(maxOf(line.values)) : null
  const slot = data.length > 0 ? plotW / data.length : plotW
  const barW = Math.min(slot * 0.62, 44)
  const stride = labelStride(data.length, 13)
  const cx = (i: number) => PAD.left + slot * i + slot / 2
  const baseY = PAD.top + plotH

  const peak = data.length ? data[totals.indexOf(maxOf(totals))] : undefined
  const summary = `${name}: ${data.length} periods, ${series.map((s) => s.label).join(', ')}${
    line ? `, with ${line.label} as a line` : ''
  }. Highest total ${formatValue(maxOf(totals))}${peak ? ` in ${peak.label}` : ''}.`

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
            let y = baseY
            return (
              <g key={d.label}>
                {series.map((s) => {
                  const h = scaleLinear(d.values[s.key] ?? 0, axis.max, plotH)
                  y -= h
                  return h > 0 ? (
                    <rect
                      key={s.key}
                      x={cx(i) - barW / 2}
                      y={y}
                      width={barW}
                      height={h}
                      fill={s.color}
                    />
                  ) : null
                })}
                {i % stride === 0 && (
                  <text x={cx(i)} y={height - 8} textAnchor="middle" className="axis-label">
                    {d.label}
                  </text>
                )}
              </g>
            )
          })}
          {line && lineAxis && (
            <g>
              <AxisTicks
                ticks={lineAxis.ticks}
                max={lineAxis.max}
                left={PAD.left}
                width={plotW}
                top={PAD.top}
                height={plotH}
                side="right"
                format={line.format}
                grid={false}
              />
              {line.values.length > 1 && (
                <polyline
                  fill="none"
                  stroke={line.color}
                  strokeWidth="2"
                  strokeLinejoin="round"
                  points={line.values
                    .map(
                      (v, i) =>
                        `${cx(i).toFixed(1)},${(baseY - scaleLinear(v, lineAxis.max, plotH)).toFixed(1)}`,
                    )
                    .join(' ')}
                />
              )}
              {line.values.map((v, i) => (
                <circle
                  key={i}
                  cx={cx(i)}
                  cy={baseY - scaleLinear(v, lineAxis.max, plotH)}
                  r="2.5"
                  fill={line.color}
                />
              ))}
            </g>
          )}
        </svg>
      </div>
      <Legend series={line ? [...series, { key: '__line', ...line }] : series} />
      <ChartTable
        caption={name}
        columns={['Period', ...series.map((s) => s.label), ...(line ? [line.label] : [])]}
        rows={data.map((d, i) => ({
          label: d.label,
          cells: [
            ...series.map((s) => formatValue(d.values[s.key] ?? 0)),
            ...(line ? [line.format(line.values[i] ?? 0)] : []),
          ],
        }))}
      />
    </figure>
  )
}
