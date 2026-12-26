import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { Expense, Timesheet } from '../lib/api'
import { ExpenseSection } from './ExpenseSection'

vi.mock('../auth/auth', () => ({
  useAuth: () => ({ can: () => true, user: { userId: 'me' } }),
}))

const expense = (over: Partial<Expense>): Expense =>
  ({
    expenseId: 'e1',
    timesheetId: 't1',
    expenseType: 'Lodging',
    expenseDate: '2026-10-06',
    description: 'Hotel',
    amount: 118,
    isBillable: true,
    isVoid: false,
    correctionStatus: 'NotApplicable',
    isEffective: true,
    needsReceipt: false,
    receipts: [],
    ...over,
  }) as Expense

const sheet = (status: string) =>
  ({
    timesheetId: 't1',
    status,
    weekStart: '2026-10-05',
    weekEnd: '2026-10-11',
  }) as Timesheet

function mount(expenses: Expense[], status = 'Draft', editable = true) {
  const posts: { url: string; body: unknown }[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      if (init?.method === 'POST') {
        posts.push({ url, body: init.body ? JSON.parse(String(init.body)) : null })
        return Promise.resolve(new Response(JSON.stringify(expenses[0])))
      }
      return Promise.resolve(new Response(JSON.stringify(expenses)))
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <ExpenseSection sheet={sheet(status)} editable={editable} />
    </QueryClientProvider>,
  )
  return posts
}

describe('ExpenseSection', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('flags an expense that needs a receipt', async () => {
    mount([expense({ needsReceipt: true, receiptRequiredOver: 75 })])
    expect(await screen.findByText('Receipt required')).toBeInTheDocument()
    expect(screen.getByText(/over \$75\.00 need a receipt/)).toBeInTheDocument()
    expect(document.getElementById('expense-e1')).toHaveClass('expense-missing')
  })

  it('shows the miles, rate and trip for mileage', async () => {
    mount([
      expense({
        expenseType: 'Mileage',
        description: 'Round trip',
        amount: 102.95,
        miles: 142,
        ratePerMile: 0.725,
        fromText: 'Home',
        toText: 'Lakeside',
      }),
    ])
    expect(await screen.findByText(/142 mi × \$0\.725, Home to Lakeside/)).toBeInTheDocument()
  })

  it('offers a correction on an approved timesheet and asks for a reason on removal', async () => {
    const posts = mount([expense({})], 'Approved', false)
    await userEvent.click(await screen.findByRole('button', { name: 'Remove' }))
    await userEvent.type(screen.getByLabelText(/Reason for removal/), 'Booked the wrong night')
    await userEvent.click(screen.getByRole('button', { name: 'Request removal' }))
    await waitFor(() => expect(posts).toHaveLength(1))
    expect(posts[0].url).toContain('/expense-correction/e1/void')
    expect(posts[0].body).toEqual({ reason: 'Booked the wrong night' })
  })

  it('shows a pending change beside the current expense and earlier versions in history', async () => {
    mount(
      [
        expense({ amount: 118 }),
        expense({
          expenseId: 'e2',
          adjustsExpenseId: 'e1',
          amount: 98,
          correctionStatus: 'Pending',
          adjustmentReason: 'Rate was lower',
        }),
      ],
      'Approved',
      false,
    )
    expect(await screen.findByText(/Change requested: \$98\.00/)).toBeInTheDocument()
    expect(screen.getByText('Reason: Rate was lower')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Withdraw' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Approve' })).toBeInTheDocument()
  })

  it('shows no correction buttons on a draft', async () => {
    mount([expense({})], 'Draft', true)
    await screen.findByText(/Hotel/)
    expect(screen.queryByRole('button', { name: 'Correct' })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Delete' })).toBeInTheDocument()
  })
})
