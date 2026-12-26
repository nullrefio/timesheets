import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { Assignment } from '../lib/api'
import { OvertimePanel } from './OvertimePanel'

vi.mock('../auth/auth', () => ({
  useAuth: () => ({ can: () => true, user: { userId: 'me' } }),
}))

const EXAMPLE = {
  description: 'Seven 8-hour days.',
  shifts: [{ day: 0, startHour: 8, hours: 8 }],
  regularPayRate: 50,
  priorPeriodRegularMinutes: 0,
  result: [{ rateType: 'Regular', minutes: 480 }],
}
const RULES = [
  {
    rule: 'Weekly40',
    name: 'Weekly 40',
    summary: 'Over 40 hours in a week is overtime.',
    thresholds: ['Overtime after 40 hours in a week.'],
    needsPeriodAnchor: false,
    needsMinimumWage: false,
    example: EXAMPLE,
  },
  {
    rule: 'EightEighty',
    name: 'Hospital 8/80',
    summary: 'Over 8 hours a day and 80 in 14 days.',
    thresholds: ['Overtime after 80 hours in 14 days.'],
    needsPeriodAnchor: true,
    needsMinimumWage: false,
    example: EXAMPLE,
  },
]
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
} as Assignment

function mount() {
  const sent: { url: string; method: string; body: Record<string, unknown> }[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      const method = init?.method ?? 'GET'
      if (method !== 'GET') {
        sent.push({ url, method, body: JSON.parse(String(init?.body)) })
        return Promise.resolve(new Response(JSON.stringify(ASSIGNMENT)))
      }
      if (url.includes('overtime-history'))
        return Promise.resolve(
          new Response(
            JSON.stringify([
              {
                fromRule: 'Unknown',
                toRule: 'Weekly40',
                reason: 'Facility default for IL: Weekly 40.',
                changedByName: 'Admin',
                changedUtc: '2026-10-14T12:00:00',
              },
            ]),
          ),
        )
      if (url.includes('overtime-rule/default'))
        return Promise.resolve(
          new Response(
            JSON.stringify({ state: 'IL', rule: 'Weekly40', reason: 'No daily rule on file.' }),
          ),
        )
      if (url.includes('overtime-rule')) return Promise.resolve(new Response(JSON.stringify(RULES)))
      if (url.includes('facility'))
        return Promise.resolve(
          new Response(JSON.stringify([{ facilityId: 'f1', name: 'Lakeside', state: 'IL' }])),
        )
      return Promise.resolve(new Response('[]'))
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <OvertimePanel assignment={ASSIGNMENT} />
    </QueryClientProvider>,
  )
  return sent
}

describe('OvertimePanel', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('shows the rule, the state default and the history', async () => {
    mount()

    expect(await screen.findByText(/Over 40 hours in a week is overtime/)).toBeInTheDocument()
    expect(await screen.findByText(/No daily rule on file/)).toBeInTheDocument()
    expect(await screen.findByText(/Facility default for IL/)).toBeInTheDocument()
  })

  it('needs a reason to change the rule, and the period start for 8/80', async () => {
    const user = userEvent.setup()
    const sent = mount()
    await screen.findByText(/Over 40 hours in a week is overtime/)

    await user.click(screen.getByRole('button', { name: 'Change rule' }))
    await user.selectOptions(await screen.findByLabelText('Overtime rule'), 'EightEighty')
    await user.type(screen.getByLabelText('First day of the 14-day period'), '2026-11-02')
    await user.type(screen.getByLabelText('Why is the rule changing?'), 'Hospital contract.')
    await user.click(screen.getByRole('button', { name: 'Save rule' }))

    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0].method).toBe('PUT')
    expect(sent[0].body).toMatchObject({
      overtimeRule: 'EightEighty',
      overtimeRuleReason: 'Hospital contract.',
      periodAnchorDate: '2026-11-02',
    })
  })
})
