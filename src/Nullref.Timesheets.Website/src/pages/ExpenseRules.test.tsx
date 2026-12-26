import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from '../components/Toast'
import ExpenseRules from './ExpenseRules'

vi.mock('../auth/auth', () => ({
  useAuth: () => ({ can: () => true, user: { userId: 'me' } }),
}))

const RATES = [
  {
    mileageRateId: 'r1',
    scope: 'Default',
    effectiveFrom: '2026-01-01',
    centsPerMile: 72.5,
  },
]
const RULES = {
  facilityId: 'f1',
  expenseMarkupPercent: 10,
  defaultReceiptRequiredOver: 75,
  policies: [
    { expenseType: 'Lodging', maxPerItem: 150, maxPerDay: null, receiptRequiredOver: null },
  ],
}

function mount() {
  const sent: { url: string; method: string; body: unknown }[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      const method = init?.method ?? 'GET'
      if (method !== 'GET') {
        sent.push({ url, method, body: init?.body ? JSON.parse(String(init.body)) : null })
        return Promise.resolve(new Response(JSON.stringify(method === 'PUT' ? RULES : RATES[0])))
      }
      if (url.includes('mileage-rate')) return Promise.resolve(new Response(JSON.stringify(RATES)))
      if (url.includes('expense-rule')) return Promise.resolve(new Response(JSON.stringify(RULES)))
      if (url.includes('facility'))
        return Promise.resolve(
          new Response(JSON.stringify([{ facilityId: 'f1', name: 'Lakeside' }])),
        )
      return Promise.resolve(new Response(JSON.stringify([])))
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <ToastProvider>
        <ExpenseRules />
      </ToastProvider>
    </QueryClientProvider>,
  )
  return sent
}

describe('ExpenseRules', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('lists the mileage rates and adds a default rate', async () => {
    const sent = mount()
    expect(await screen.findByText('Everyone (default)', { selector: 'td' })).toBeInTheDocument()
    expect(screen.queryByLabelText('Effective from')).not.toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Add rate' }))
    await userEvent.type(screen.getByLabelText('Effective from'), '2027-01-01')
    await userEvent.type(screen.getByLabelText('Cents per mile'), '73')
    await userEvent.click(screen.getByRole('button', { name: 'Save rate' }))
    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0].body).toMatchObject({
      scope: 'Default',
      effectiveFrom: '2027-01-01',
      centsPerMile: 73,
    })
  })

  it('saves a facility markup and caps, leaving empty boxes as no limit', async () => {
    const sent = mount()
    await screen.findByRole('option', { name: 'Lakeside' })
    await userEvent.selectOptions(screen.getByLabelText('Facility'), 'f1')
    const markup = await screen.findByLabelText(/Markup on billed expenses/)
    expect(markup).toHaveValue(10)
    await userEvent.clear(markup)
    await userEvent.type(markup, '12')
    await userEvent.click(screen.getByRole('button', { name: 'Save rules' }))
    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0].method).toBe('PUT')
    expect(sent[0].body).toEqual({
      expenseMarkupPercent: 12,
      policies: [
        { expenseType: 'Lodging', maxPerItem: 150, maxPerDay: null, receiptRequiredOver: null },
      ],
    })
  })
})
