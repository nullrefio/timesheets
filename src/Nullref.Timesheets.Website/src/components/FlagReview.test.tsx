import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { FlagBadge } from './FlagBadge'
import { FlagReview } from './FlagReview'

const flag = (over: object) => ({
  flagId: 'f1',
  kind: 'NoBreak',
  severity: 'Warning',
  message: 'Monday: 8 hours with no break.',
  shiftEntryId: 's1',
  expenseId: null,
  isAcknowledged: false,
  acknowledgedByName: null,
  acknowledgedUtc: null,
  note: null,
  ...over,
})

function mount(flags: object[], canAcknowledge = true) {
  const sent: { url: string; body: unknown }[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      const json = (v: unknown) => Promise.resolve(new Response(JSON.stringify(v)))
      if (init?.method === 'POST') {
        sent.push({ url, body: JSON.parse(String(init.body)) })
        return json(flag({ isAcknowledged: true }))
      }
      return json(flags)
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <FlagReview id="t1" canAcknowledge={canAcknowledge} />
    </QueryClientProvider>,
  )
  return sent
}

describe('FlagReview', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('lists what looks unusual and acknowledges one with a note', async () => {
    const sent = mount([flag({}), flag({ flagId: 'f2', severity: 'Alert', message: 'Overlap.' })])
    const user = userEvent.setup()
    expect(await screen.findByText('Monday: 8 hours with no break.')).toBeInTheDocument()
    expect(screen.getByText('Review (2 open)')).toBeInTheDocument()

    await user.click(screen.getAllByRole('button', { name: 'Acknowledge' })[0])
    await user.type(screen.getByLabelText('Note (optional)'), 'Checked with the unit')
    await user.click(screen.getByRole('button', { name: 'Mark reviewed' }))

    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0].url).toContain('/timesheet/t1/flag/f1/acknowledge')
    expect(sent[0].body).toEqual({ note: 'Checked with the unit' })
  })

  it('shows who reviewed a flag and offers no button for it', async () => {
    mount([
      flag({
        isAcknowledged: true,
        acknowledgedByName: 'Alex Approver',
        acknowledgedUtc: '2026-10-14T12:00:00Z',
        note: 'Fine',
      }),
    ])
    expect(await screen.findByText(/Reviewed by Alex Approver/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Acknowledge' })).not.toBeInTheDocument()
  })

  it('hides the button from someone who may only look', async () => {
    mount([flag({})], false)
    await screen.findByText('Monday: 8 hours with no break.')
    expect(screen.queryByRole('button', { name: 'Acknowledge' })).not.toBeInTheDocument()
  })

  it('renders nothing when there are no flags', async () => {
    mount([])
    await waitFor(() => expect(screen.queryByText(/Loading flags/)).not.toBeInTheDocument())
    expect(screen.queryByText(/Review/)).not.toBeInTheDocument()
  })
})

describe('FlagBadge', () => {
  it('says how many, in words', () => {
    render(<FlagBadge count={2} severity="Alert" />)
    expect(screen.getByText(/2 flags/)).toBeInTheDocument()
  })
  it('is absent at zero', () => {
    const { container } = render(<FlagBadge count={0} />)
    expect(container).toBeEmptyDOMElement()
  })
})
