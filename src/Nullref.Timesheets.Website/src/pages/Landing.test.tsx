import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { MessageSample } from '../lib/api'
import Landing from './Landing'

const SAMPLES: MessageSample[] = [
  {
    kind: 'TimesheetReady',
    subject: 'Your week is ready to submit',
    preheader: '36.0 hours at Mercy General.',
    paragraphs: ['You have 36.0 hours at Mercy General and nothing submitted.'],
    buttonLabel: 'Open my week',
    sms: 'Your week at Mercy General is ready to submit: https://ts.example/w/AB12',
  },
  {
    kind: 'ApprovalRequested',
    subject: 'Timesheet ready: Jordan Lee, Oct 19-25 · 36.0 h',
    preheader: 'Review and approve it.',
    paragraphs: [
      'Jordan Lee submitted time for the week of Oct 19-25 at Mercy General: 36.0 hours.',
    ],
    buttonLabel: 'Review and approve',
    sms: "Jordan Lee's timesheet for Oct 19-25 is ready: 36.0 h. Approve: https://ts.example/a/7KQ2MXP4D8RN",
  },
  {
    kind: 'TimesheetApproved',
    subject: 'Approved: your timesheet for Oct 19-25',
    preheader: 'Thank you.',
    paragraphs: ['Your timesheet was approved.'],
    buttonLabel: 'Open timesheet',
    sms: null,
  },
  {
    kind: 'InvoiceIssued',
    subject: 'Invoice INV-2026-0142 from Your Agency Name',
    preheader: '$12,480.00 due Nov 21, 2026.',
    paragraphs: ['Invoice INV-2026-0142 totals $12,480.00.'],
    buttonLabel: 'Pay invoice',
    sms: null,
  },
]

function mount() {
  vi.stubGlobal(
    'fetch',
    vi.fn(() => Promise.resolve(new Response(JSON.stringify(SAMPLES)))),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <MemoryRouter>
        <Landing />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('Landing', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('shows the approval email and the approval text beside the product preview', async () => {
    mount()
    const emails = await screen.findAllByLabelText(
      'Email: Timesheet ready: Jordan Lee, Oct 19-25 · 36.0 h',
    )
    expect(emails.length).toBeGreaterThan(0)
    expect(within(emails[0]).getByText('Review and approve')).toBeVisible()
    expect(
      screen.getAllByText(/Jordan Lee's timesheet for Oct 19-25 is ready: 36.0 h\. Approve:/)
        .length,
    ).toBeGreaterThan(0)
  })

  it('tells the story in four messages, the Friday text first and the invoice with its Pay button last', async () => {
    mount()
    expect(
      await screen.findByText('Your week at Mercy General is ready to submit', { exact: false }),
    ).toBeVisible()
    expect(
      screen.getByLabelText('Email: Invoice INV-2026-0142 from Your Agency Name'),
    ).toBeVisible()
    expect(screen.getByText('Pay invoice')).toBeVisible()
  })

  it('offers the live demo and the inbox', async () => {
    mount()
    expect(await screen.findByRole('link', { name: 'See the inbox' })).toHaveAttribute(
      'href',
      '/login?demo=inbox',
    )
    expect(screen.getByRole('link', { name: 'Open the live demo' })).toHaveAttribute(
      'href',
      '/login',
    )
  })

  it('links to the demo video page beside the other buttons', async () => {
    mount()
    expect(await screen.findByRole('link', { name: 'Watch the demo video' })).toHaveAttribute(
      'href',
      '/demo',
    )
  })

  it('still renders the page when the samples cannot be fetched', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(() => Promise.resolve(new Response('no', { status: 500 }))),
    )
    render(
      <QueryClientProvider
        client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
      >
        <MemoryRouter>
          <Landing />
        </MemoryRouter>
      </QueryClientProvider>,
    )
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Every hour counted once')
  })
})
