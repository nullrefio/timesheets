import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from '../components/Toast'
import BillingSettings from './BillingSettings'

const can = vi.fn((..._p: string[]) => true)
vi.mock('../auth/auth', () => ({ useAuth: () => ({ can, user: {} }) }))

const BILLING = {
  facilityId: 'f1',
  facilityName: 'Lakeside',
  primaryName: 'Accounts Payable',
  primaryEmail: 'ap@lakeside.test',
  invoiceReminders: true,
  contacts: [{ name: 'Controller', email: 'c@lakeside.test', isCc: true }],
}

function mount() {
  const sent: { url: string; method: string; body: Record<string, unknown> }[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      const json = (v: unknown) => Promise.resolve(new Response(JSON.stringify(v)))
      if (init?.method === 'PUT') {
        sent.push({ url, method: 'PUT', body: JSON.parse(String(init.body)) })
        return json(BILLING)
      }
      if (url.endsWith('/facility/f1/billing')) return json(BILLING)
      if (url.endsWith('/facility')) return json([{ facilityId: 'f1', name: 'Lakeside' }])
      return json([])
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <ToastProvider>
        <BillingSettings />
      </ToastProvider>
    </QueryClientProvider>,
  )
  return sent
}

async function choose(user: ReturnType<typeof userEvent.setup>) {
  await screen.findByRole('option', { name: 'Lakeside' })
  await user.selectOptions(screen.getByLabelText('Facility'), 'f1')
}

describe('BillingSettings', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
    can.mockImplementation(() => true)
  })

  it('shows nothing until a facility is chosen, then its contacts', async () => {
    mount()
    const user = userEvent.setup()
    expect(screen.queryByText('Main contact')).not.toBeInTheDocument()

    await choose(user)

    expect(await screen.findByLabelText('Email')).toHaveValue('ap@lakeside.test')
    expect(screen.getByLabelText('Name of contact 1')).toHaveValue('Controller')
    expect(screen.getByLabelText('Copy contact 1 on the main email')).toBeChecked()
  })

  it('saves the whole set: main contact, extra contacts and the reminder switch', async () => {
    const sent = mount()
    const user = userEvent.setup()
    await choose(user)
    await screen.findByLabelText('Email')

    await user.click(screen.getByRole('button', { name: 'Add contact' }))
    await user.type(screen.getByLabelText('Name of contact 2'), 'Purchasing')
    await user.type(screen.getByLabelText('Email of contact 2'), 'buy@lakeside.test')
    await user.click(screen.getByLabelText('Copy contact 2 on the main email'))
    await user.click(screen.getByRole('button', { name: 'Remove contact 1' }))
    await user.click(screen.getByRole('switch', { name: /Email reminders/ }))
    await user.click(screen.getByRole('button', { name: 'Save billing contacts' }))

    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0].url).toContain('/facility/f1/billing')
    expect(sent[0].body).toEqual({
      primaryName: 'Accounts Payable',
      primaryEmail: 'ap@lakeside.test',
      invoiceReminders: false,
      contacts: [{ name: 'Purchasing', email: 'buy@lakeside.test', isCc: false }],
    })
  })

  it('is read-only without InvoiceManage', async () => {
    can.mockImplementation((...p: string[]) => !p.includes('InvoiceManage'))
    mount()
    await choose(userEvent.setup())

    expect(await screen.findByLabelText('Email')).toBeDisabled()
    expect(screen.queryByRole('button', { name: 'Save billing contacts' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Add contact' })).not.toBeInTheDocument()
  })
})
