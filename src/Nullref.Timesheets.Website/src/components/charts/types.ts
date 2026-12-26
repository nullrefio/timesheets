/** A series in a chart. `color` is a CSS colour taken from a token, e.g. `var(--color-chart-regular)`. */
export interface ChartSeries {
  key: string
  label: string
  color: string
}
