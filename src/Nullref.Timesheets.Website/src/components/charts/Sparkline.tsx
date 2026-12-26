import { maxOf, scaleLinear } from './scale'

/** A tiny trend line. Pure SVG; `values` are plotted left to right on a 0..max scale. */
export function Sparkline({
  values,
  label,
  width = 96,
  height = 28,
  color = 'var(--color-chart-billed)',
}: {
  values: number[]
  /** Accessible summary, e.g. "Billed per week, last 12 weeks: 4.1k to 6.8k". */
  label: string
  width?: number
  height?: number
  color?: string
}) {
  const pad = 3
  const max = maxOf(values)
  const innerW = width - 2 * pad
  const innerH = height - 2 * pad
  const step = values.length > 1 ? innerW / (values.length - 1) : 0
  const pts = values.map((v, i) => ({
    x: pad + (values.length > 1 ? i * step : innerW / 2),
    y: pad + innerH - scaleLinear(v, max, innerH),
  }))
  const last = pts[pts.length - 1]
  return (
    <span role="img" aria-label={label} className="spark">
      <svg width={width} height={height} viewBox={`0 0 ${width} ${height}`} aria-hidden="true">
        {pts.length > 1 && (
          <polyline
            points={pts.map((p) => `${p.x.toFixed(1)},${p.y.toFixed(1)}`).join(' ')}
            fill="none"
            stroke={color}
            strokeWidth="1.75"
            strokeLinejoin="round"
            strokeLinecap="round"
          />
        )}
        {last && <circle cx={last.x} cy={last.y} r="2.25" fill={color} />}
      </svg>
    </span>
  )
}
