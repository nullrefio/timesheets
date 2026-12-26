import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { PayrollBatchListItem, TimesheetListItem } from '../lib/api'
import { Sidebar } from '../components/Sidebar'
import { pageOf } from '../test/pages'
import Approvals from './Approvals'
import { PayrollList } from './Payroll'

vi.mock('../components/ThemeToggle', () => ({ ThemeToggle: () => null }))
vi.mock('../auth/auth', () => ({
  useAuth: () => ({
    can: () => true,
    user: { userId: 'me', role: 'Admin', displayName: 'Ada Admin', email: 'ada@example.test' },
    signOut: () => undefined,
  }),
}))

const sheet = (i: number): TimesheetListItem =>
  ({
    timesheetId: `t${i}`,
    clinicianName: `Clinician ${String(i).padStart(2, '0')}`,
    facilityName: 'Lakeside',
    weekStart: '2026-10-19',
    weekEnd: '2026-10-25',
    status: 'Submitted',
    totalPaidMinutes: 600,
    expenseTotal: 0,
    pendingCorrectionCount: 0,
  }) as TimesheetListItem

const batch = (i: number): PayrollBatchListItem =>
  ({
    payrollBatchId: `p${i}`,
    status: 'Exported',
    periodStart: '2026-09-01',
    periodEnd: '2026-09-14',
    payDate: '2026-09-18',
    totalAmount: 1000,
    totalMinutes: 6000,
    lineCount: 3,
    clinicianCount: 2,
    w2Amount: 600,
    contractor1099Amount: 400,
  }) as PayrollBatchListItem

const WAITING = 140
const BATCHES = 30

function mount(ui: React.ReactNode) {
  const calls: string[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string) => {
      calls.push(url.replace('/api/v1', ''))
      const u = new URL(url, 'http://x')
      const json = (body: unknown) => Promise.resolve(new Response(JSON.stringify(body)))
      const slice = <T,>(all: T[], fields: string[] = []) => {
        const page = Number(u.searchParams.get('PageNumber') ?? 1)
        const size = Number(u.searchParams.get('PageSize') ?? 25)
        return pageOf(all.slice((page - 1) * size, page * size), {
          pageNumber: page,
          pageSize: size,
          totalItems: all.length,
          sortableFields: fields,
        })
      }
      if (u.pathname.endsWith('/timesheet'))
        return json(
          slice(
            Array.from({ length: WAITING }, (_, i) => sheet(i + 1)),
            ['weekStart'],
          ),
        )
      if (u.pathname.endsWith('/payroll-batch'))
        return json(
          slice(
            Array.from({ length: BATCHES }, (_, i) => batch(i + 1)),
            ['periodStart', 'payDate', 'status'],
          ),
        )
      if (u.pathname.endsWith('/message/unread-count')) return json({ count: 0 })
      return Promise.resolve(new Response('{}', { status: 404 }))
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <MemoryRouter>{ui}</MemoryRouter>
    </QueryClientProvider>,
  )
  return calls
}

describe('Approvals', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('pages the waiting timesheets and asks the server for each page', async () => {
    const calls = mount(<Approvals />)
    expect(await screen.findByText('Showing 1-25 of 140')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Last' }))
    expect(await screen.findByText('Showing 126-140 of 140')).toBeInTheDocument()
    expect(calls.some((c) => c.includes('Status=Submitted') && c.includes('PageNumber=6'))).toBe(
      true,
    )
  })
})

describe('Sidebar', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('shows the number waiting from the server count, fetching one row', async () => {
    const calls = mount(<Sidebar />)
    expect(await screen.findByLabelText('140 waiting')).toBeInTheDocument()
    expect(calls.some((c) => c.includes('Status=Submitted') && c.includes('PageSize=1'))).toBe(true)
  })
})

describe('PayrollList', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('pages the batch cards and sorts from the menu', async () => {
    const calls = mount(<PayrollList />)
    expect(await screen.findByText('Showing 1-25 of 30')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Next' }))
    expect(await screen.findByText('Showing 26-30 of 30')).toBeInTheDocument()
    await userEvent.selectOptions(screen.getByLabelText('Sort by'), 'Latest pay date first')
    await waitFor(() => expect(calls.some((c) => c.includes('Order=payDate%2Cdesc'))).toBe(true))
    expect(await screen.findByText('Showing 1-25 of 30')).toBeInTheDocument()
  })
})
