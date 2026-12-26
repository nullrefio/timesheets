import { scaleLinear } from './scale'

/**
 * Horizontal grid lines with value labels, drawn inside a chart's <svg>. `side` picks which edge carries the labels.
 * The plot area runs from y=top (value max) to y=top+height (value 0).
 */
export function AxisTicks({
  ticks,
  max,
  left,
  width,
  top,
  height,
  side = 'left',
  format,
  grid = true,
}: {
  ticks: number[]
  max: number
  left: number
  width: number
  top: number
  height: number
  side?: 'left' | 'right'
  format: (value: number) => string
  grid?: boolean
}) {
  const x = side === 'left' ? left - 6 : left + width + 6
  return (
    <g className="axis">
      {ticks.map((t) => {
        const y = top + height - scaleLinear(t, max, height)
        return (
          <g key={t}>
            {grid && (
              <line
                x1={left}
                x2={left + width}
                y1={y}
                y2={y}
                className={t === 0 ? 'axis-base' : 'axis-grid'}
              />
            )}
            <text
              x={x}
              y={y}
              dy="0.32em"
              textAnchor={side === 'left' ? 'end' : 'start'}
              className="axis-label"
            >
              {format(t)}
            </text>
          </g>
        )
      })}
    </g>
  )
}
