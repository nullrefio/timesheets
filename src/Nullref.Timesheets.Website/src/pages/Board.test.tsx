import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { TimesheetListItem, TimesheetStatus } from '../lib/api'
import { ToastProvider } from '../components/Toast'
import { pageOf } from '../test/pages'
import Board from './Board'

vi.mock('../auth/auth', () => ({
  useAuth: () => ({ can: () => true, user: { userId: 'me' } }),
}))

const sheet = (id: string, status: TimesheetStatus, name = `Clinician ${id}`): TimesheetListItem =>
  ({
    timesheetId: id,
    assignmentId: 'a',
    clinicianId: 'c',
    clinicianName: name,
    facilityId: 'f',
    facilityName: 'Lakeside',
    weekStart: '2026-10-19',
    weekEnd: '2026-10-25',
    status,
    totalPaidMinutes: 600,
    expenseTotal: 0,
    pendingCorrectionCount: 0,
    workerType: 'W2',
    assignmentTitle: 'Locum RN',
    overtimeMinutes: 0,
    submissionCount: 1,
    approverAttestationRequired: false,
  }) as TimesheetListItem

/** 60 approved timesheets and one submitted; the server shows 25 a page. */
const APPROVED = Array.from({ length: 60 }, (_, i) => sheet(`a${i}`, 'Approved'))
const SUBMITTED = [sheet('s1', 'Submitted', 'Priya Nair')]

function mount(at = '/timesheets') {
  const calls: string[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string) => {
      calls.push(url.replace('/api/v1', ''))
      const u = new URL(url, 'http://x')
      const json = (body: unknown) => Promise.resolve(new Response(JSON.stringify(body)))
      if (u.pathname.endsWith('/facility')) return json([])
      if (u.pathname.endsWith('/timesheet/board'))
        return json({
          pageSize: 25,
          columns: (['Draft', 'Submitted', 'Rejected', 'Approved', 'Invoiced'] as const).map(
            (status) => {
              const all = status === 'Approved' ? APPROVED : status === 'Submitted' ? SUBMITTED : []
              return {
                status,
                count: all.length,
                totalPaidMinutes: all.length * 600,
                billTotal: all.length * 100,
                items: all.slice(0, 25),
              }
            },
          ),
        })
      if (u.pathname.endsWith('/timesheet')) {
        const status = u.searchParams.get('Status')
        const page = Number(u.searchParams.get('PageNumber') ?? 1)
        const size = Number(u.searchParams.get('PageSize') ?? 25)
        const all = [...SUBMITTED, ...APPROVED].filter((t) => !status || t.status === status)
        return json(
          pageOf(all.slice((page - 1) * size, page * size), {
            pageNumber: page,
            pageSize: size,
            totalItems: all.length,
            sortableFields: ['weekStart', 'clinicianName', 'status', 'totalPaidMinutes'],
          }),
        )
      }
      return Promise.resolve(new Response('{}', { status: 404 }))
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <MemoryRouter initialEntries={[at]}>
        <ToastProvider>
          <Board />
        </ToastProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )
  return calls
}

describe('Board', () => {
  beforeEach(() => window.localStorage.removeItem('timesheets:timesheets-view'))
  afterEach(() => {
    window.localStorage.clear()
    vi.unstubAllGlobals()
  })

  it('shows the server totals for every column, not just the cards it loaded', async () => {
    mount()
    expect(await screen.findByText(/61 timesheets/)).toBeInTheDocument()
    const approved = screen.getByRole('region', { name: 'Approved' })
    expect(within(approved).getAllByRole('link')).toHaveLength(25)
    expect(within(approved).getByText('60')).toBeInTheDocument()
  })

  it('loads the next page of one column when asked, and only that column', async () => {
    const calls = mount()
    const approved = await screen.findByRole('region', { name: 'Approved' })
    await userEvent.click(within(approved).getByRole('button', { name: 'Load more (35 left)' }))
    await waitFor(() => expect(within(approved).getAllByRole('link')).toHaveLength(50))
    expect(calls.some((c) => c.includes('Status=Approved') && c.includes('PageNumber=2'))).toBe(
      true,
    )
    expect(calls.filter((c) => c.includes('PageNumber=2'))).toHaveLength(1)
    await userEvent.click(within(approved).getByRole('button', { name: 'Load more (10 left)' }))
    await waitFor(() => expect(within(approved).getAllByRole('link')).toHaveLength(60))
    expect(within(approved).queryByRole('button', { name: /Load more/ })).not.toBeInTheDocument()
  })

  it('opens narrowed to the clinician the overview linked to, and clears it on request', async () => {
    const calls = mount('/timesheets?clinicianId=c9&for=Casey%20Nurse')

    expect(await screen.findByText(/Showing only Casey Nurse/)).toBeInTheDocument()
    await waitFor(() =>
      expect(
        calls.some((c) => c.includes('/timesheet/board') && c.includes('ClinicianId=c9')),
      ).toBe(true),
    )
    const before = calls.length
    await userEvent.click(screen.getByRole('button', { name: 'Show everyone' }))
    await waitFor(() => expect(screen.queryByText(/Showing only/)).not.toBeInTheDocument())
    await waitFor(() =>
      expect(
        calls
          .slice(before)
          .some((c) => c.includes('/timesheet/board') && !c.includes('ClinicianId')),
      ).toBe(true),
    )
  })

  it('opens narrowed to an account manager from the overview', async () => {
    const calls = mount('/timesheets?accountManagerId=u1&for=Avery%20Accounts')

    expect(
      await screen.findByText(/Showing only assignments managed by Avery Accounts/),
    ).toBeInTheDocument()
    await waitFor(() => expect(calls.some((c) => c.includes('AccountManagerUserId=u1'))).toBe(true))
  })

  it('a link that names a status opens the list of that status', async () => {
    const calls = mount('/timesheets?status=Submitted')

    expect(await screen.findByText('Priya Nair')).toBeInTheDocument()
    expect(calls.some((c) => c.includes('/timesheet?') && c.includes('Status=Submitted'))).toBe(
      true,
    )
    expect(screen.getByLabelText('Status')).toHaveValue('Submitted')
  })

  it('sends the filters to the server instead of filtering what it has', async () => {
    const calls = mount()
    await screen.findByRole('region', { name: 'Approved' })
    await userEvent.selectOptions(screen.getByLabelText('Worker type'), 'Contractor1099')
    await waitFor(() =>
      expect(
        calls.some(
          (c) => c.includes('/timesheet/board') && c.includes('WorkerType=Contractor1099'),
        ),
      ).toBe(true),
    )
    await userEvent.type(screen.getByLabelText('Search'), 'priya')
    await waitFor(() => expect(calls.some((c) => c.includes('Search=priya'))).toBe(true))
  })

  it('the table view pages, sorts and filters by status on the server', async () => {
    window.localStorage.setItem('timesheets:timesheets-view', 'table')
    const calls = mount()
    expect(await screen.findByText('Showing 1-25 of 61')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Next' }))
    expect(await screen.findByText('Showing 26-50 of 61')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: /Hours/ }))
    await waitFor(() => expect(calls.some((c) => c.includes('Order=totalPaidMinutes'))).toBe(true))
    expect(await screen.findByText('Showing 1-25 of 61')).toBeInTheDocument()

    await userEvent.selectOptions(screen.getByLabelText('Status'), 'Submitted')
    await waitFor(() => expect(calls.some((c) => c.includes('Status=Submitted'))).toBe(true))
    expect(await screen.findByText('Priya Nair')).toBeInTheDocument()
  })
})
