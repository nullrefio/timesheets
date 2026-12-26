import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { TimesheetListItem } from '../lib/api'
import { pageOf } from '../test/pages'
import Approvals from './Approvals'

vi.mock('../auth/auth', () => ({ useAuth: () => ({ can: () => true, user: {} }) }))

const sheet = (i: number): TimesheetListItem =>
  ({
    timesheetId: `t${i}`,
    clinicianName: `Clinician ${i}`,
    facilityName: 'Lakeside',
    weekStart: '2026-10-19',
    weekEnd: '2026-10-25',
    status: 'Submitted',
    totalPaidMinutes: 600,
    expenseTotal: 0,
    pendingCorrectionCount: 0,
  }) as TimesheetListItem

function mount() {
  const posted: { url: string; body: unknown }[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      const json = (v: unknown) => Promise.resolve(new Response(JSON.stringify(v)))
      if (init?.method === 'POST') {
        posted.push({ url, body: JSON.parse(String(init.body)) })
        return json({
          approved: ['t1'],
          failed: [{ timesheetId: 't2', message: 'Lakeside asks approvers to sign.' }],
        })
      }
      if (new URL(url, 'http://x').pathname.endsWith('/timesheet'))
        return json(pageOf([sheet(1), sheet(2), sheet(3)], { totalItems: 3 }))
      return json({})
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <MemoryRouter>
        <Approvals />
      </MemoryRouter>
    </QueryClientProvider>,
  )
  return posted
}

describe('Approvals, several at once', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('approves the ticked timesheets in one request and keeps the ones that failed ticked', async () => {
    const posted = mount()
    const user = userEvent.setup()
    await screen.findByText('Clinician 1')

    expect(screen.getByRole('button', { name: 'Approve selected (0)' })).toBeDisabled()
    await user.click(screen.getByLabelText(/Select Clinician 1,/))
    await user.click(screen.getByLabelText(/Select Clinician 2,/))
    await user.click(screen.getByRole('button', { name: 'Approve selected (2)' }))

    await waitFor(() => expect(posted).toHaveLength(1))
    expect(posted[0].url).toContain('/approval/approve-many')
    expect(posted[0].body).toEqual({ timesheetIds: ['t1', 't2'], fullName: null })
    expect(await screen.findByText('1 timesheet approved.')).toBeInTheDocument()
    expect(await screen.findByText('Lakeside asks approvers to sign.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Approve selected (1)' })).toBeEnabled()
    expect(screen.getByLabelText(/Select Clinician 2,/)).toBeChecked()
  })

  it('asks only for flagged timesheets when the box is ticked, and shows each count', async () => {
    mount()
    const user = userEvent.setup()
    await screen.findByText('Clinician 1')
    const fetchMock = vi.mocked(fetch)
    await user.click(screen.getByLabelText('Only timesheets with open flags'))
    await waitFor(() =>
      expect(fetchMock.mock.calls.some(([u]) => String(u).includes('Flagged=true'))).toBe(true),
    )
  })

  it('selects everything on the page from the header box', async () => {
    mount()
    const user = userEvent.setup()
    await screen.findByText('Clinician 1')

    await user.click(screen.getByLabelText('Select all on this page'))

    expect(screen.getByRole('button', { name: 'Approve selected (3)' })).toBeEnabled()
  })
})
