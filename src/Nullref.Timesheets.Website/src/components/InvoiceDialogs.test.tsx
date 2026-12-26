import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from './Toast'
import { IssueInvoiceDialog, RecordPaymentDialog } from './InvoiceDialogs'

type Sent = { url: string; method: string; body: Record<string, unknown> }

function stub(reply: unknown) {
  const sent: Sent[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      sent.push({
        url,
        method: init?.method ?? 'GET',
        body: init?.body ? (JSON.parse(String(init.body)) as Record<string, unknown>) : {},
      })
      return Promise.resolve(new Response(JSON.stringify(reply)))
    }),
  )
  return sent
}

function wrap(node: React.ReactNode) {
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <ToastProvider>{node}</ToastProvider>
    </QueryClientProvider>,
  )
}

describe('IssueInvoiceDialog', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('emails the billing contacts unless the box is cleared', async () => {
    const sent = stub({ invoiceNumber: 'INV-1', sentUtc: '2026-10-14T12:00:00' })
    const onClose = vi.fn()
    wrap(
      <IssueInvoiceDialog
        invoice={{ invoiceId: 'i1', facilityName: 'Lakeside' }}
        onClose={onClose}
      />,
    )
    const box = screen.getByRole('switch', { name: /Email the invoice/ })
    expect(box).toBeChecked()

    await userEvent.click(screen.getByRole('button', { name: 'Issue invoice' }))

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(sent[0].url).toContain('/invoice/i1/issue')
    expect(sent[0].body).toEqual({ emailToBilling: true })
  })

  it('issues without emailing when the box is cleared', async () => {
    const sent = stub({ invoiceNumber: 'INV-1', sentUtc: null })
    wrap(
      <IssueInvoiceDialog
        invoice={{ invoiceId: 'i1', facilityName: 'Lakeside' }}
        onClose={vi.fn()}
      />,
    )

    await userEvent.click(screen.getByRole('switch', { name: /Email the invoice/ }))
    await userEvent.click(screen.getByRole('button', { name: 'Issue invoice' }))

    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0].body).toEqual({ emailToBilling: false })
  })
})

describe('RecordPaymentDialog', () => {
  afterEach(() => vi.unstubAllGlobals())

  const invoice = { invoiceId: 'i1', invoiceNumber: 'INV-1', amountDue: 1600 }

  it('starts with the amount due and sends the payment', async () => {
    const sent = stub({ invoiceNumber: 'INV-1', status: 'Paid', amountDue: 0 })
    const onClose = vi.fn()
    wrap(<RecordPaymentDialog invoice={invoice} onClose={onClose} />)
    expect(screen.getByLabelText('Amount received')).toHaveValue('1600.00')

    await userEvent.selectOptions(screen.getByLabelText('How it was paid'), 'Ach')
    await userEvent.type(screen.getByLabelText('Check number or reference'), ' ACH 77 ')
    await userEvent.click(screen.getByRole('button', { name: 'Record payment' }))

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(sent[0].url).toContain('/invoice/i1/payment')
    expect(sent[0].method).toBe('POST')
    expect(sent[0].body).toMatchObject({ amount: 1600, method: 'Ach', reference: 'ACH 77' })
    expect(sent[0].body.receivedDate).toMatch(/^\d{4}-\d{2}-\d{2}$/)
  })

  it('will not record more than is due, or nothing', async () => {
    stub({})
    wrap(<RecordPaymentDialog invoice={invoice} onClose={vi.fn()} />)
    const amount = screen.getByLabelText('Amount received')
    const record = screen.getByRole('button', { name: 'Record payment' })

    await userEvent.clear(amount)
    await userEvent.type(amount, '1600.01')
    expect(record).toBeDisabled()
    await userEvent.clear(amount)
    expect(record).toBeDisabled()
    await userEvent.type(amount, '0')
    expect(record).toBeDisabled()
    await userEvent.clear(amount)
    await userEvent.type(amount, '250.5')
    expect(record).toBeEnabled()
  })

  it('says how much is still due after a part payment', async () => {
    stub({ invoiceNumber: 'INV-1', status: 'Issued', amountDue: 1350 })
    wrap(<RecordPaymentDialog invoice={invoice} onClose={vi.fn()} />)

    await userEvent.clear(screen.getByLabelText('Amount received'))
    await userEvent.type(screen.getByLabelText('Amount received'), '250')
    await userEvent.click(screen.getByRole('button', { name: 'Record payment' }))

    expect(await screen.findByText('Recorded $250.00; $1,350.00 still due.')).toBeInTheDocument()
  })
})
