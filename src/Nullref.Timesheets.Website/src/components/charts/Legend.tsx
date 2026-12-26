import type { ChartSeries } from './types'

/** Swatch + label for each series. Text is always present, so colour is never the only cue. */
export function Legend({
  series,
  className,
}: {
  series: Pick<ChartSeries, 'key' | 'label' | 'color'>[]
  className?: string
}) {
  return (
    <ul className={className ? `legend ${className}` : 'legend'}>
      {series.map((s) => (
        <li key={s.key}>
          <span className="legend-swatch" style={{ background: s.color }} aria-hidden="true" />
          {s.label}
        </li>
      ))}
    </ul>
  )
}
