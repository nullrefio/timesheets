import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import PayRules from './PayRules'

const RULE = {
  rule: 'ColoradoDaily',
  name: 'Colorado daily',
  summary: 'Over 12 hours in a day or 12 straight hours.',
  thresholds: ['Overtime after 12 hours in a day.'],
  needsPeriodAnchor: false,
  needsMinimumWage: false,
  example: {
    description: 'One 14-hour shift.',
    shifts: [{ day: 1, startHour: 7, hours: 14 }],
    regularPayRate: 50,
    priorPeriodRegularMinutes: 0,
    result: [
      { rateType: 'Regular', minutes: 720 },
      { rateType: 'Overtime', minutes: 120 },
    ],
  },
}

describe('PayRules', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('lists every rule from the API with its worked example, and no known-gaps box', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(() => Promise.resolve(new Response(JSON.stringify([RULE])))),
    )

    render(
      <QueryClientProvider
        client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
      >
        <MemoryRouter>
          <PayRules />
        </MemoryRouter>
      </QueryClientProvider>,
    )

    expect(await screen.findByRole('heading', { name: 'Colorado daily' })).toBeInTheDocument()
    expect(screen.getByText('Overtime after 12 hours in a day.')).toBeInTheDocument()
    expect(screen.getByText(/One 14-hour shift/)).toBeInTheDocument()
    expect(screen.getByText(/2 h overtime/)).toBeInTheDocument()
    expect(screen.queryByText(/known gaps/i)).toBeNull()
  })

  it('shows one overtime rule at a time, chosen by its tab', async () => {
    const other = {
      ...RULE,
      rule: 'Weekly40',
      name: 'Weekly over 40',
      thresholds: ['Over 40 a week.'],
    }
    vi.stubGlobal(
      'fetch',
      vi.fn(() => Promise.resolve(new Response(JSON.stringify([RULE, other])))),
    )

    render(
      <QueryClientProvider
        client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
      >
        <MemoryRouter>
          <PayRules />
        </MemoryRouter>
      </QueryClientProvider>,
    )

    expect(await screen.findByRole('tab', { name: 'Colorado daily', selected: true })).toBeVisible()
    expect(screen.queryByText('Over 40 a week.')).toBeNull()
    fireEvent.click(screen.getByRole('tab', { name: 'Weekly over 40' }))
    expect(screen.getByText('Over 40 a week.')).toBeInTheDocument()
    expect(screen.queryByText('Overtime after 12 hours in a day.')).toBeNull()
    fireEvent.keyDown(screen.getByRole('tab', { name: 'Weekly over 40' }), { key: 'ArrowRight' })
    expect(screen.getByRole('tab', { name: 'Colorado daily', selected: true })).toBeVisible()
  })
})
