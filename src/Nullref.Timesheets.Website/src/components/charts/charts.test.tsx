import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { BarPairs, SegmentedBar, Sparkline, StackedBars } from '.'

const series = [
  { key: 'reg', label: 'Regular', color: 'var(--color-chart-regular)' },
  { key: 'ot', label: 'Overtime', color: 'var(--color-chart-ot)' },
]

describe('StackedBars', () => {
  it('has an accessible name and a data table', () => {
    render(
      <StackedBars
        name="Hours by week"
        series={series}
        data={[
          { label: 'Oct 5', values: { reg: 40, ot: 4 } },
          { label: 'Oct 12', values: { reg: 36 } },
        ]}
      />,
    )
    expect(screen.getByRole('img', { name: /Hours by week/ })).toBeTruthy()
    expect(screen.getByRole('table', { name: 'Hours by week' })).toBeTruthy()
    expect(screen.getByRole('cell', { name: '40' })).toBeTruthy()
  })

  it('renders an all-zero series without NaN geometry', () => {
    const { container } = render(
      <StackedBars name="Empty" series={series} data={[{ label: 'W1', values: {} }]} />,
    )
    expect(container.innerHTML).not.toContain('NaN')
  })

  it('renders with no data at all', () => {
    const { container } = render(<StackedBars name="None" series={series} data={[]} />)
    expect(container.innerHTML).not.toContain('NaN')
  })

  it('adds the line series to the legend and table', () => {
    render(
      <StackedBars
        name="Hours and billed"
        series={series}
        data={[{ label: 'W1', values: { reg: 10 } }]}
        line={{
          label: 'Billed',
          color: 'var(--color-chart-billed)',
          values: [900],
          format: (v) => `$${v}`,
        }}
      />,
    )
    expect(screen.getAllByText('Billed').length).toBeGreaterThan(0)
    expect(screen.getByRole('cell', { name: '$900' })).toBeTruthy()
  })
})

describe('BarPairs', () => {
  it('shows both series and the note in the table', () => {
    render(
      <BarPairs
        name="Billed vs pay"
        a={{ key: 'b', label: 'Billed', color: 'var(--color-chart-billed)' }}
        b={{ key: 'p', label: 'Pay', color: 'var(--color-chart-paid)' }}
        data={[{ label: 'W1', a: 100, b: 70, note: '30%' }]}
      />,
    )
    expect(screen.getByRole('img', { name: /Billed vs pay/ })).toBeTruthy()
    expect(screen.getByRole('cell', { name: '30%' })).toBeTruthy()
  })
})

describe('SegmentedBar', () => {
  it('names every segment in the label', () => {
    render(
      <SegmentedBar
        name="Timesheets by status"
        segments={[
          { key: 'a', label: 'Draft', color: 'var(--color-status-draft)', value: 3 },
          { key: 'b', label: 'Approved', color: 'var(--color-status-approved)', value: 9 },
        ]}
      />,
    )
    expect(screen.getByRole('img').getAttribute('aria-label')).toBe(
      'Timesheets by status: Draft 3, Approved 9',
    )
  })

  it('draws an empty track when everything is zero', () => {
    const { container } = render(
      <SegmentedBar
        name="Nothing"
        segments={[{ key: 'a', label: 'Draft', color: 'var(--color-status-draft)', value: 0 }]}
      />,
    )
    expect(container.querySelectorAll('.segbar > span')).toHaveLength(0)
  })
})

describe('Sparkline', () => {
  it('has its label and survives one point and zeros', () => {
    const { container } = render(<Sparkline values={[0]} label="Billed per week" />)
    expect(screen.getByRole('img', { name: 'Billed per week' })).toBeTruthy()
    expect(container.innerHTML).not.toContain('NaN')
  })
})
