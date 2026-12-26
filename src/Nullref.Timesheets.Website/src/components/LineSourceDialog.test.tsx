import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { InvoiceLineSource } from '../lib/api'
import { LineSourceBody, LineSourceDialog } from './LineSourceDialog'

const source: InvoiceLineSource = {
  invoiceId: 'i1',
  invoiceLineId: 'l1',
  kind: 'Time',
  description: 'Casey Nurse, Overtime',
  amount: 195,
  timesheetId: 't1',
  assignmentId: 'a1',
  clinicianName: 'Casey Nurse',
  facilityName: 'Lakeside',
  weekStart: '2026-10-05',
  overtimeRule: 'Weekly40',
  overtimeRuleDescription: 'Hours over 40 in the week are overtime.',
  ruleApplied: 'Overtime rule Weekly 40: Hours over 40 in the week are overtime.',
  rate: {
    rateType: 'Overtime',
    rateCardName: 'Standard',
    effectiveFrom: '2026-09-01',
    effectiveTo: null,
    cardBillRate: 97.5,
  },
  shifts: [
    {
      start: '2026-10-05T08:00:00',
      end: '2026-10-05T16:30:00',
      unpaidBreakMinutes: 30,
      paidMinutes: 480,
      shiftType: 'Regular',
      unit: null,
      isCorrection: false,
    },
    {
      start: '2026-10-06T08:00:00',
      end: '2026-10-06T16:30:00',
      unpaidBreakMinutes: 30,
      paidMinutes: 480,
      shiftType: 'Regular',
      unit: null,
      isCorrection: true,
    },
  ],
  expense: null,
  approval: {
    clinicianSignedName: 'Casey Nurse',
    clinicianSignedUtc: '2026-10-09T14:00:00',
    approvedByName: 'Pat Approver',
    approvedUtc: '2026-10-10T09:00:00',
    approvedViaLink: true,
    approverSignedName: 'Patricia Approver',
    approverIpAddress: '203.0.113.7',
  },
  note: null,
}

const show = (s: InvoiceLineSource) =>
  render(
    <MemoryRouter>
      <LineSourceBody source={s} />
    </MemoryRouter>,
  )

describe('LineSourceBody', () => {
  it('shows the timesheet, the shifts, the rate, the rule and who approved and signed', () => {
    show(source)

    expect(screen.getByRole('link', { name: /Casey Nurse, week of/ })).toHaveAttribute(
      'href',
      '/timesheets/t1',
    )
    const shifts = screen.getByRole('region', { name: 'Shifts' })
    expect(within(shifts).getAllByRole('row')).toHaveLength(1 + 2)
    expect(within(shifts).getByText(/corrected/)).toBeInTheDocument()
    expect(screen.getByText(/on the rate card "Standard"/)).toBeInTheDocument()
    expect(screen.getByText(/Hours over 40 in the week are overtime\./)).toBeInTheDocument()
    expect(screen.getByText(/Approved by Pat Approver from the emailed link/)).toBeInTheDocument()
    expect(
      screen.getByText(/Signed as Patricia Approver\. From 203\.0\.113\.7\./),
    ).toBeInTheDocument()
    expect(screen.getByText(/The clinician signed as Casey Nurse/)).toBeInTheDocument()
  })

  it('explains an expense line and says when the timesheet is gone', () => {
    show({
      ...source,
      kind: 'Expense',
      shifts: [],
      rate: null,
      overtimeRule: null,
      overtimeRuleDescription: null,
      ruleApplied: null,
      approval: null,
      expense: {
        expenseType: 'Mileage',
        expenseDate: '2026-10-07',
        description: 'To the clinic',
        billAmount: 42.5,
        receiptCount: 1,
      },
      note: 'The timesheet behind this line is no longer available.',
    })

    expect(screen.getByText(/Mileage expense on/)).toBeInTheDocument()
    expect(screen.getByText(/1 receipt\)/)).toBeInTheDocument()
    expect(
      screen.getByText('The timesheet behind this line is no longer available.'),
    ).toBeInTheDocument()
    expect(screen.queryByRole('region', { name: 'Shifts' })).toBeNull()
  })
})

describe('LineSourceDialog', () => {
  afterEach(() => {
    window.sessionStorage.clear()
    vi.unstubAllGlobals()
  })

  it('asks for the line, shows it, and closes', async () => {
    window.sessionStorage.setItem('timesheets:token', 'tok')
    const calls: string[] = []
    vi.stubGlobal(
      'fetch',
      vi.fn((url: string) => {
        calls.push(url.replace('/api/v1', ''))
        return Promise.resolve(new Response(JSON.stringify(source)))
      }),
    )
    const closed = vi.fn()
    render(
      <QueryClientProvider
        client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
      >
        <MemoryRouter>
          <LineSourceDialog invoiceId="i1" lineId="l1" onClose={closed} />
        </MemoryRouter>
      </QueryClientProvider>,
    )

    expect(await screen.findByText(/Approved by Pat Approver/)).toBeInTheDocument()
    expect(calls).toEqual(['/invoice/i1/line/l1/source'])
    expect(screen.getByRole('heading', { name: 'Where did this come from?' })).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Close' }))
    expect(closed).toHaveBeenCalled()
  })
})
