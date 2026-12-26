import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { InvoiceListItem } from '../lib/api'
import { ToastProvider } from '../components/Toast'
import { pageOf } from '../test/pages'
import { InvoiceList } from './Invoices'

const saved: string[] = []
vi.mock('../lib/download', () => ({ saveBlob: (_b: Blob, name: string) => saved.push(name) }))

vi.mock('../auth/auth', () => ({
  useAuth: () => ({ can: () => true, user: { userId: 'me' } }),
}))

const invoice = (n: number, status: InvoiceListItem['status']): InvoiceListItem =>
  ({
    invoiceId: `i${n}`,
    facilityId: 'f',
    facilityName: 'Lakeside',
    invoiceNumber: status === 'Draft' ? null : `INV-${String(n).padStart(5, '0')}`,
    status,
    periodStart: '2026-09-01',
    periodEnd: '2026-09-14',
    dueDate: '2026-10-14',
    total: 1000 + n,
    paidAmount: status === 'Paid' ? 1000 + n : 0,
    amountDue: status === 'Paid' ? 0 : 1000 + n,
  }) as InvoiceListItem

const ALL = [
  ...Array.from({ length: 70 }, (_, i) => invoice(i + 1, 'Issued')),
  ...Array.from({ length: 5 }, (_, i) => invoice(100 + i, 'Paid')),
]

function mount(at = '/invoices') {
  const calls: string[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string) => {
      calls.push(url.replace('/api/v1', ''))
      const u = new URL(url, 'http://x')
      const json = (body: unknown) => Promise.resolve(new Response(JSON.stringify(body)))
      if (u.pathname.endsWith('/invoice')) {
        const status = u.searchParams.get('Status')
        const page = Number(u.searchParams.get('PageNumber') ?? 1)
        const size = Number(u.searchParams.get('PageSize') ?? 25)
        const found = ALL.filter((i) => !status || i.status === status)
        return json(
          pageOf(found.slice((page - 1) * size, page * size), {
            pageNumber: page,
            pageSize: size,
            totalItems: found.length,
            sortableFields: ['invoiceNumber', 'total', 'status'],
          }),
        )
      }
      if (u.pathname.endsWith('/accounting-export')) return Promise.resolve(new Response('file'))
      return Promise.resolve(new Response('{}', { status: 404 }))
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <MemoryRouter initialEntries={[at]}>
        <ToastProvider>
          <InvoiceList />
        </ToastProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )
  return calls
}

describe('InvoiceList', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('pages through every invoice and says how many there are', async () => {
    const calls = mount()
    expect(await screen.findByText('Showing 1-25 of 75')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Next' }))
    expect(await screen.findByText('Showing 26-50 of 75')).toBeInTheDocument()
    expect(calls.some((c) => c.includes('PageNumber=2'))).toBe(true)
  })

  it('a status tab asks the server for that status and goes back to page 1', async () => {
    const calls = mount()
    await userEvent.click(await screen.findByRole('button', { name: 'Next' }))
    await screen.findByText('Showing 26-50 of 75')
    await userEvent.click(screen.getByRole('button', { name: 'Paid' }))
    await waitFor(() => expect(calls.some((c) => c.includes('Status=Paid'))).toBe(true))
    expect(await screen.findByText('INV-00100')).toBeInTheDocument()
    expect(screen.queryByRole('navigation', { name: 'Pagination' })).not.toBeInTheDocument() // 5 invoices fit one page
  })

  it('opens on the tab the overview linked to', async () => {
    const calls = mount('/invoices?tab=open')

    expect(await screen.findByText('Showing 1-25 of 70')).toBeInTheDocument()
    expect(calls.some((c) => c.includes('Status=Issued'))).toBe(true)
    expect(screen.getByRole('button', { name: 'Open' })).toHaveAttribute('aria-pressed', 'true')
  })

  it('sorts from the heading and searches by number or facility', async () => {
    const calls = mount()
    await userEvent.click(await screen.findByRole('button', { name: /Total/ }))
    await waitFor(() => expect(calls.some((c) => c.includes('Order=total'))).toBe(true))
    await userEvent.type(screen.getByLabelText('Search'), 'lake')
    await waitFor(() => expect(calls.some((c) => c.includes('Search=lake'))).toBe(true))
  })

  it('records a payment from the row instead of marking the invoice paid', async () => {
    mount()
    const user = userEvent.setup()
    await screen.findByText('Showing 1-25 of 75')
    expect(screen.queryByRole('button', { name: 'Mark paid' })).not.toBeInTheDocument()

    await user.click(screen.getAllByRole('button', { name: 'Record payment' })[0])

    expect(await screen.findByLabelText('Amount received')).toHaveValue('1001.00')
  })

  it('downloads the accounting file for the range in the chosen format', async () => {
    const calls = mount()
    const user = userEvent.setup()
    await screen.findByText('Showing 1-25 of 75')
    await user.selectOptions(screen.getByLabelText('File'), 'QuickBooksDesktopIif')
    await user.click(screen.getByRole('button', { name: 'Download file' }))

    await waitFor(() => expect(saved.some((n) => n.endsWith('-quickbooks.iif'))).toBe(true))
    expect(
      calls.some(
        (c) =>
          c.includes('/invoice/accounting-export') && c.includes('format=QuickBooksDesktopIif'),
      ),
    ).toBe(true)
  })
})
