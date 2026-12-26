import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { describe, expect, it } from 'vitest'
import type { ReportMarginRow, ReportSummary } from '../lib/api'
import {
  CashForecastCard,
  CredentialsCard,
  CycleTimeCard,
  DsoCard,
  FlagsCard,
  MarginCard,
  OvertimeCard,
  RevenueAtRiskCard,
  RunwayCard,
} from './OverviewCards'

type Cash = NonNullable<ReportSummary['cashForecast']>
type Risk = NonNullable<ReportSummary['revenueAtRisk']>

const show = (ui: React.ReactElement) => render(<MemoryRouter>{ui}</MemoryRouter>)

const row = (id: string | null, name: string, margin: number): ReportMarginRow => ({
  id,
  name,
  billedAmount: margin * 4,
  payAmount: margin * 3,
  marginAmount: margin,
  marginPercent: 25,
  weeklyMargin: [margin / 2, margin / 2],
})

describe('MarginCard', () => {
  const margin = {
    byFacility: Array.from({ length: 10 }, (_, i) => row(`f${i}`, `Facility ${i}`, 1000 - i)),
    byClinician: [row('c1', 'Casey Nurse', 600)],
    byAccountManager: [row('u1', 'Avery Accounts', 500), row(null, 'Unassigned', 100)],
  }

  it('shows the biggest facilities first, each leading to the board filtered to it', async () => {
    show(<MarginCard margin={margin} />)

    expect(screen.getAllByRole('row')).toHaveLength(1 + 8)
    expect(screen.getByRole('link', { name: 'Facility 0' })).toHaveAttribute(
      'href',
      '/timesheets?facilityId=f0',
    )
    await userEvent.click(screen.getByRole('button', { name: 'Show all 10' }))
    expect(screen.getAllByRole('row')).toHaveLength(1 + 10)
  })

  it('switches to clinicians and to account managers, and leaves Unassigned unlinked', async () => {
    show(<MarginCard margin={margin} />)

    await userEvent.click(screen.getByRole('button', { name: 'Clinician' }))
    expect(screen.getByRole('link', { name: 'Casey Nurse' })).toHaveAttribute(
      'href',
      '/timesheets?clinicianId=c1&for=Casey%20Nurse',
    )

    await userEvent.click(screen.getByRole('button', { name: 'Account manager' }))
    expect(screen.getByRole('link', { name: 'Avery Accounts' })).toHaveAttribute(
      'href',
      '/timesheets?accountManagerId=u1&for=Avery%20Accounts',
    )
    expect(screen.getByText('Unassigned')).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Unassigned' })).toBeNull()
  })

  it('says so when nothing was approved', () => {
    show(<MarginCard margin={{ byFacility: [], byClinician: [], byAccountManager: [] }} />)

    expect(screen.getByText('No approved time in this period yet.')).toBeInTheDocument()
  })
})

describe('CashForecastCard', () => {
  const bucket = (
    startDay: number,
    endDay: number,
    over: Partial<Cash['buckets'][number]> = {},
  ) => ({
    startDay,
    endDay,
    collected: 0,
    openInvoices: 0,
    approvedNotInvoiced: 0,
    submittedWeighted: 0,
    ...over,
  })
  const cash: Cash = {
    approvalRate: 0.6667,
    buckets: [
      bucket(-89, -60, { collected: 1000 }),
      bucket(-59, -30, { collected: 2000 }),
      bucket(-29, 0, { collected: 3000 }),
      bucket(1, 30, { openInvoices: 1600 }),
      bucket(31, 60, { approvedNotInvoiced: 2600, submittedWeighted: 1733.33 }),
      bucket(61, 90),
    ],
  }

  it('adds up what was collected and what is expected within 30, 60 and 90 days', () => {
    show(<CashForecastCard cash={cash} />)

    expect(screen.getByText('Collected, last 90 days').nextSibling).toHaveTextContent('$6,000')
    expect(screen.getByText('Expected within 30 days').nextSibling).toHaveTextContent('$1,600')
    expect(screen.getByText('Expected within 60 days').nextSibling).toHaveTextContent('$5,933')
    expect(screen.getByText('Expected within 90 days').nextSibling).toHaveTextContent('$5,933')
    expect(screen.getByText(/approved \(67%\)/)).toBeInTheDocument()
  })

  it('has the numbers in a table for people who cannot see the chart', () => {
    show(<CashForecastCard cash={cash} />)

    const table = screen.getByRole('table', { name: 'Cash collected and expected' })
    expect(within(table).getByRole('row', { name: /Next 30 days/ })).toBeInTheDocument()
  })
})

describe('DsoCard', () => {
  it('compares with 90 days ago, higher being slower', () => {
    const { rerender } = show(<DsoCard dso={{ days: 55.4, previousDays: 50 }} />)
    expect(screen.getByText('55.4 days')).toBeInTheDocument()
    expect(screen.getByText(/5\.4 days slower than 90 days ago \(50\.0\)/)).toBeInTheDocument()

    rerender(
      <MemoryRouter>
        <DsoCard dso={{ days: 40, previousDays: 45.5 }} />
      </MemoryRouter>,
    )
    expect(screen.getByText(/5\.5 days faster/)).toBeInTheDocument()
  })

  it('does not invent a figure when nothing was invoiced', () => {
    show(<DsoCard dso={{ days: null, previousDays: null }} />)

    expect(screen.getByText('-')).toBeInTheDocument()
    expect(screen.getByText('Nothing invoiced in the last 90 days.')).toBeInTheDocument()
  })
})

describe('RevenueAtRiskCard', () => {
  const risk: Risk = {
    waitingOnApproversAmount: 48210,
    waitingOnApproversCount: 6,
    stages: [
      { stage: 'DraftPastWeekEnd', count: 2, amount: 5200 },
      { stage: 'SubmittedOverTwoDays', count: 7, amount: 48210 },
      { stage: 'Rejected', count: 1, amount: 2600 },
      { stage: 'ApprovedNotInvoiced', count: 4, amount: 10400 },
      { stage: 'Overdue', count: 3, amount: 7800 },
    ],
  }

  it('leads with what is waiting on approvers and links every stage to where it can be worked', () => {
    show(<RevenueAtRiskCard risk={risk} />)

    expect(screen.getByText('$48,210 waiting on 6 approvers')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Draft past week end' })).toHaveAttribute(
      'href',
      '/timesheets?status=Draft',
    )
    expect(screen.getByRole('link', { name: 'Submitted over 2 days' })).toHaveAttribute(
      'href',
      '/timesheets?status=Submitted',
    )
    expect(screen.getByRole('link', { name: 'Rejected' })).toHaveAttribute(
      'href',
      '/timesheets?status=Rejected',
    )
    expect(screen.getByRole('link', { name: 'Approved, not invoiced' })).toHaveAttribute(
      'href',
      '/timesheets?status=Approved',
    )
    expect(screen.getByRole('link', { name: 'Overdue invoices' })).toHaveAttribute(
      'href',
      '/invoices?tab=open',
    )
    expect(screen.getByText('$7,800')).toBeInTheDocument()
  })

  it('uses the singular for one approver, and says when nobody is waited on', () => {
    const { rerender } = show(
      <RevenueAtRiskCard
        risk={{ ...risk, waitingOnApproversCount: 1, waitingOnApproversAmount: 2600 }}
      />,
    )
    expect(screen.getByText('$2,600 waiting on 1 approver')).toBeInTheDocument()

    rerender(
      <MemoryRouter>
        <RevenueAtRiskCard
          risk={{ ...risk, waitingOnApproversCount: 0, waitingOnApproversAmount: 0 }}
        />
      </MemoryRouter>,
    )
    expect(screen.getByText('Nothing is waiting on approvers.')).toBeInTheDocument()
  })
})

describe('CycleTimeCard', () => {
  const step = (
    name: ReportSummary['cycleTime']['steps'][number]['step'],
    median: number | null,
    p90: number | null,
    samples: number,
  ) => ({
    step: name,
    medianDays: median,
    p90Days: p90,
    samples,
  })

  it('gives median and 90th percentile for each step, and the total at the median', () => {
    show(
      <CycleTimeCard
        cycle={{
          steps: [
            step('ShiftEndToSubmitted', 2, 2, 3),
            step('SubmittedToApproved', 2, 3.6, 3),
            step('ApprovedToInvoiced', 3, 3, 1),
            step('InvoicedToPaid', null, null, 0),
          ],
          weekly: [
            { weekStart: '2026-09-21', medianDays: 3 },
            { weekStart: '2026-09-28', medianDays: null },
            { weekStart: '2026-10-05', medianDays: 6 },
          ],
        }}
      />,
    )

    const approved = screen.getByText('3.6 d').closest('tr') as HTMLElement
    expect(within(approved).getByText('Submitted to approved')).toBeInTheDocument()
    expect(within(approved).getByText('2.0 d')).toBeInTheDocument()
    const unpaid = screen
      .getAllByRole('row', { name: /Invoiced to paid/ })
      .filter((r) => within(r).queryAllByText('-').length === 2)
    expect(unpaid).toHaveLength(1)
    expect(screen.getByText(/about 7\.0 days at the median/)).toBeInTheDocument()
    expect(
      screen.getByRole('img', {
        name: /Median days from shift end to approval, by week: 3\.0 to 6\.0/,
      }),
    ).toBeInTheDocument()
  })

  it('says so when nothing has been approved', () => {
    show(
      <CycleTimeCard cycle={{ steps: [step('ShiftEndToSubmitted', null, null, 0)], weekly: [] }} />,
    )

    expect(screen.getByText('Nothing has been approved in this period yet.')).toBeInTheDocument()
  })
})

describe('OvertimeCard', () => {
  const exposure: ReportSummary['overtimeExposure'] = {
    byFacility: [
      {
        id: 'f1',
        name: 'Lakeside',
        totalMinutes: 2700,
        overtimeMinutes: 270,
        doubleTimeMinutes: 0,
        leaks: ['BillMultiplierBelowPay'],
      },
      {
        id: 'f2',
        name: 'Elsewhere',
        totalMinutes: 0,
        overtimeMinutes: 0,
        doubleTimeMinutes: 0,
        leaks: ['NoBillRate'],
      },
    ],
    byClinician: [
      {
        id: 'c1',
        name: 'Casey Nurse',
        totalMinutes: 2700,
        overtimeMinutes: 300,
        doubleTimeMinutes: 60,
        leaks: [],
      },
    ],
  }

  it('shows the premium share and names each margin leak', () => {
    show(<OvertimeCard exposure={exposure} />)

    const leaks = screen.getByRole('list', { name: 'Margin leaks' })
    expect(
      within(leaks).getByText(/Bill multiplier is below the pay multiplier/),
    ).toBeInTheDocument()
    expect(within(leaks).getByText(/Overtime is paid but has no bill rate/)).toBeInTheDocument()
    const lakeside = screen.getByRole('row', { name: /Lakeside/ })
    expect(within(lakeside).getByText('10%')).toBeInTheDocument()
    expect(within(lakeside).getByText('4.5 h')).toBeInTheDocument()
  })

  it('switches to clinicians', async () => {
    show(<OvertimeCard exposure={exposure} />)

    await userEvent.click(screen.getByRole('button', { name: 'Clinician' }))

    const casey = screen.getByRole('row', { name: /Casey Nurse/ })
    expect(within(casey).getByText('13%')).toBeInTheDocument()
    expect(within(casey).getByText('1 h')).toBeInTheDocument()
  })
})

describe('RunwayCard', () => {
  const item = (id: string, name: string, daysLeft: number, source?: string) => ({
    assignmentId: id,
    clinicianName: name,
    facilityName: 'Lakeside',
    endDate: '2026-11-04',
    daysLeft,
    weeklyBilled: 2600,
    revenueAtStake: 2600 * Math.ceil(daysLeft / 7),
    externalSource: source ?? null,
    externalReference: source ? 'HH-1' : null,
  })
  const runway = [item('a1', 'Casey Nurse', 21, 'Hirehub'), item('a2', 'Dana Doctor', 45)]

  it('lists what ends in 30 days, the revenue at stake and a way to extend it', () => {
    show(<RunwayCard runway={runway} />)

    expect(
      screen.getByText(/1 assignment ends with \$7,800 of billing at stake/),
    ).toBeInTheDocument()
    expect(screen.getByRole('cell', { name: 'Casey Nurse' })).toBeInTheDocument()
    expect(screen.getByText('in 21 days')).toBeInTheDocument()
    expect(screen.getByText('Hirehub HH-1')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: /Extend/ })).toHaveAttribute(
      'href',
      '/assignments?select=a1',
    )
    expect(screen.queryByRole('cell', { name: 'Dana Doctor' })).toBeNull()
  })

  it('widens to 60 days', async () => {
    show(<RunwayCard runway={runway} />)

    await userEvent.click(screen.getByRole('button', { name: '60 days' }))

    expect(screen.getByRole('cell', { name: 'Dana Doctor' })).toBeInTheDocument()
    expect(screen.getByText(/2 assignments end/)).toBeInTheDocument()
  })

  it('leaves the money out when the caller cannot see bill rates', () => {
    show(<RunwayCard runway={[{ ...runway[0], weeklyBilled: null, revenueAtStake: null }]} />)

    expect(screen.getByText(/1 assignment ends\./)).toBeInTheDocument()
    expect(screen.queryByText(/at stake/)).toBeNull()
  })
})

describe('CredentialsCard and FlagsCard', () => {
  it('counts credentials and says which have already expired', () => {
    show(
      <CredentialsCard
        credentials={{
          count: 2,
          expiredCount: 1,
          items: [
            {
              clinicianId: 'c1',
              clinicianName: 'Casey Nurse',
              credentialType: 'RN license',
              expiresDate: '2026-10-01',
              daysLeft: -13,
            },
            {
              clinicianId: 'c1',
              clinicianName: 'Casey Nurse',
              credentialType: 'BLS',
              expiresDate: '2026-10-24',
              daysLeft: 10,
            },
          ],
        }}
      />,
    )

    expect(screen.getByRole('link', { name: '2 credentials' })).toHaveAttribute(
      'href',
      '/credentials',
    )
    expect(screen.getByText(/1 already expired/)).toBeInTheDocument()
    expect(screen.getByText(/RN license, expired Oct 1, 2026/)).toBeInTheDocument()
    expect(screen.getByText(/BLS, expires Oct 24, 2026 \(10 days\)/)).toBeInTheDocument()
  })

  it('says when nothing is expiring', () => {
    show(<CredentialsCard credentials={{ count: 0, expiredCount: 0, items: [] }} />)

    expect(screen.getByText('Nothing expires in the next 30 days.')).toBeInTheDocument()
  })

  it('lists open flags by kind with their severity, each leading to the flagged timesheets', () => {
    show(
      <FlagsCard
        flags={[
          { kind: 'LongShift', count: 2, severity: 'Alert' },
          { kind: 'NoBreak', count: 1, severity: 'Warning' },
        ]}
      />,
    )

    expect(screen.getByRole('link', { name: 'Long shift' })).toHaveAttribute(
      'href',
      '/timesheets?flagged=1',
    )
    expect(screen.getByText('2 flags')).toBeInTheDocument()
    expect(screen.getByText('1 flag')).toBeInTheDocument()
  })

  it('says when there are none', () => {
    show(<FlagsCard flags={[]} />)

    expect(screen.getByText('No open flags.')).toBeInTheDocument()
  })
})
