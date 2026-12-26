import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { Earnings as EarningsData } from '../lib/api'
import Earnings from './Earnings'

let clinicianId: string | null = 'c1'
vi.mock('../auth/auth', () => ({
  useAuth: () => ({ user: { userId: 'me', role: 'Clinician', clinicianId } }),
}))

const DATA: EarningsData = {
  thisWeek: {
    timesheetId: 't1',
    weekStart: '2026-10-12',
    facilityName: 'Lakeside',
    status: 'Draft',
    minutes: 2400,
    gross: 2000,
    isProjection: true,
  },
  lastPay: {
    payDate: '2026-10-09',
    periodStart: '2026-09-28',
    periodEnd: '2026-10-04',
    gross: 1850.5,
    reimbursements: 40,
  },
  nextPayDate: '2026-10-16',
  payFrequency: 'Weekly',
  year: 2026,
  yearToDateGross: 4400,
  yearToDate: [
    { rateType: 'Regular', isStipend: false, minutes: 4800, amount: 4000 },
    { rateType: 'MealsStipend', isStipend: true, minutes: 0, amount: 400 },
  ],
  weeks: [
    {
      timesheetId: 't1',
      weekStart: '2026-10-12',
      facilityName: 'Lakeside',
      status: 'Draft',
      minutes: 2400,
      gross: 2000,
      isProjection: true,
    },
    {
      timesheetId: 't0',
      weekStart: '2026-10-05',
      facilityName: 'Lakeside',
      status: 'Approved',
      minutes: 2400,
      gross: 2200,
      isProjection: false,
    },
  ],
}

function mount(data: EarningsData) {
  vi.stubGlobal(
    'fetch',
    vi.fn(() => Promise.resolve(new Response(JSON.stringify(data)))),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <MemoryRouter>
        <Earnings />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('Earnings', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
    clinicianId = 'c1'
  })

  it('shows this week as a projection, the last pay, the year and the next pay date', async () => {
    mount(DATA)
    const summary = await screen.findByLabelText('Earnings summary')
    expect(within(summary).getByText('This week (projected)')).toBeInTheDocument()
    expect(summary).toHaveTextContent('$2,000.00')
    expect(summary).toHaveTextContent('40.00 h, not approved yet')
    expect(summary).toHaveTextContent('$1,850.50')
    expect(summary).toHaveTextContent('plus $40.00 reimbursed')
    expect(summary).toHaveTextContent('$4,400.00')
    expect(summary).toHaveTextContent('Weekly')
    expect(
      screen.getByText(/Tax and withholding are handled by the payroll provider/),
    ).toBeVisible()
  })

  it('splits the year by kind of pay with stipends marked, and opens a week', async () => {
    mount(DATA)
    expect(await screen.findByText('Meals stipend (stipend)')).toBeInTheDocument()
    expect(screen.getByText('Regular')).toBeInTheDocument()
    const rows = screen.getAllByRole('link')
    expect(rows[0]).toHaveAttribute('href', '/timesheets/t1')
    expect(screen.getByText('$2,000.00 (projected)')).toBeInTheDocument()
    expect(screen.getByText('$2,200.00')).toBeInTheDocument()
  })

  it('says so plainly when there is nothing yet', async () => {
    mount({
      ...DATA,
      thisWeek: null,
      lastPay: null,
      nextPayDate: null,
      payFrequency: 'Unknown',
      yearToDateGross: 0,
      yearToDate: [],
      weeks: [],
    })
    expect(await screen.findByText('No timesheet for this week yet')).toBeInTheDocument()
    expect(screen.getByText('Nothing has been paid through this system yet')).toBeInTheDocument()
    expect(screen.getByText('Your agency has not entered a pay schedule yet')).toBeInTheDocument()
    expect(screen.getByText('No approved weeks yet this year')).toBeInTheDocument()
  })

  it('says the account is not a clinician instead of asking the API, which would refuse', () => {
    clinicianId = null
    mount(DATA)
    expect(screen.getByText(/not linked to a clinician/)).toBeInTheDocument()
    expect(fetch).not.toHaveBeenCalled()
  })
})
