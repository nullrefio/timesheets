import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from '../components/Toast'
import Assignments from './Assignments'

vi.mock('../auth/auth', () => ({
  useAuth: () => ({ can: () => true, user: { userId: 'me' } }),
}))

const ASSIGNMENT = {
  assignmentId: 'a1',
  clinicianId: 'c1',
  clinicianName: 'Casey Nurse',
  facilityId: 'f1',
  facilityName: 'Lakeside',
  startDate: '2026-11-02',
  endDate: '2027-01-29',
  overtimeRule: 'Weekly40',
  status: 'Active',
}
const LIMIT = {
  fiscalYear: 2026,
  locality: 'Chicago',
  state: 'IL',
  lodging: 223,
  mealsAndIncidentals: 92,
  isStandardRate: false,
}

const page = (items: unknown[]) => ({
  items,
  totalItems: items.length,
  pageNumber: 1,
  pageSize: 25,
  totalPages: 1,
  sortableFields: [],
  noCount: false,
  noCountLookAhead: 0,
  isLastPage: true,
})

function mount(at = '/assignments') {
  const sent: { url: string; method: string; body: { lines: Record<string, unknown>[] } }[] = []
  const saved: { url: string; body: Record<string, unknown> }[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      const method = init?.method ?? 'GET'
      if (method === 'PUT') {
        saved.push({ url, body: JSON.parse(String(init?.body)) })
        return Promise.resolve(new Response(JSON.stringify({ ...ASSIGNMENT })))
      }
      if (method === 'POST') {
        sent.push({ url, method, body: JSON.parse(String(init?.body)) })
        return Promise.resolve(new Response(JSON.stringify({ rateCardId: 'r1', lines: [] })))
      }
      const reply = (data: unknown) => Promise.resolve(new Response(JSON.stringify(data)))
      if (url.includes('account-managers')) return reply([{ userId: 'u1', name: 'Avery Accounts' }])
      if (url.includes('gsa-per-diem')) return reply(LIMIT)
      if (url.includes('overtime-history')) return reply([])
      if (url.includes('overtime-rule/default'))
        return reply({ state: 'IL', rule: 'Weekly40', reason: 'No daily rule.' })
      if (url.includes('overtime-rule')) return reply([])
      if (url.includes('facility')) return reply([])
      if (url.includes('rate-card') || url.includes('shift-template')) return reply([])
      if (/\/assignment\/[^/?]+$/.test(url)) return reply(ASSIGNMENT)
      return reply(page([ASSIGNMENT]))
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <ToastProvider>
        <MemoryRouter initialEntries={[at]}>
          <Assignments />
        </MemoryRouter>
      </ToastProvider>
    </QueryClientProvider>,
  )
  return { sent, saved }
}

describe('Assignments rate card', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('shows the GSA maximum, warns above it and saves each stipend with its unit', async () => {
    const user = userEvent.setup()
    const { sent } = mount()

    await user.click(await screen.findByRole('button', { name: 'Rates' }))
    expect(await screen.findByRole('dialog', { name: 'Rate cards' })).toBeInTheDocument()
    await user.click(await screen.findByRole('button', { name: 'Add rate card' }))

    await user.type(screen.getByLabelText('Effective from'), '2026-11-02')
    await user.click(screen.getByRole('tab', { name: 'Hourly' }))
    await user.type(screen.getByLabelText('Regular pay rate'), '50')
    await user.click(screen.getByRole('tab', { name: 'Stipends' }))
    expect(await screen.findByText(/GSA FY2026 max for Chicago/)).toBeInTheDocument()
    await user.type(screen.getByLabelText('Meals stipend pay rate'), '120')
    expect(await screen.findByText('Above the GSA maximum of $92.00')).toBeInTheDocument()
    await user.clear(screen.getByLabelText('Meals stipend pay rate'))
    await user.type(screen.getByLabelText('Meals stipend pay rate'), '80')
    expect(screen.queryByText(/Above the GSA maximum/)).toBeNull()
    await user.type(screen.getByLabelText('Housing stipend pay rate'), '1400')
    await user.click(screen.getByRole('button', { name: 'Save rate card' }))

    await waitFor(() => expect(sent).toHaveLength(1))
    const lines = sent[0].body.lines
    expect(lines.find((l) => l.rateType === 'MealsStipend')).toMatchObject({
      payRate: 80,
      stipendUnit: 'Day',
    })
    expect(lines.find((l) => l.rateType === 'HousingStipend')).toMatchObject({
      payRate: 1400,
      stipendUnit: 'Week',
    })
    expect(lines.find((l) => l.rateType === 'Regular')).toMatchObject({ stipendUnit: null })
  })
})

describe('Assignments account manager', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('saves the assignment unchanged apart from the chosen account manager', async () => {
    const user = userEvent.setup()
    const { saved } = mount()

    await user.selectOptions(
      await screen.findByLabelText('Account manager for Casey Nurse at Lakeside'),
      'Avery Accounts',
    )

    await waitFor(() => expect(saved).toHaveLength(1))
    expect(saved[0].url).toContain('/assignment/a1')
    expect(saved[0].body).toMatchObject({
      clinicianId: 'c1',
      facilityId: 'f1',
      startDate: '2026-11-02',
      endDate: '2027-01-29',
      overtimeRule: 'Weekly40',
      status: 'Active',
      accountManagerUserId: 'u1',
    })
  })

  it('opens the assignment the overview linked to', async () => {
    mount('/assignments?select=a1')

    expect(await screen.findByRole('dialog', { name: 'Rate cards' })).toBeInTheDocument()
  })
})
