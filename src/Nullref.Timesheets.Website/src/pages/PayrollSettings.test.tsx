import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from '../components/Toast'
import PayrollSettings from './PayrollSettings'

vi.mock('../auth/auth', () => ({ useAuth: () => ({ can: () => true, user: {} }) }))

const SETTING = {
  companyCode: 'NRF',
  batchIdPrefix: 'TS',
  contractorAccount: '',
  expenseAccount: '',
  payFrequency: 'Unknown',
  payAnchorDate: null,
  nextPayDate: null,
  codes: [
    { key: 'Rate:Holiday', label: 'Holiday hours', slot: 'Hours', code: 'HOL', defaultCode: 'HOL' },
    {
      key: 'Expense:Mileage',
      label: 'Mileage reimbursement',
      slot: 'Earnings',
      code: 'MIL',
      defaultCode: 'MIL',
    },
  ],
}

const CLINICIAN = (n: number, type: string, file: string | null) => ({
  clinicianId: `c${n}`,
  appUserId: null,
  firstName: `First${n}`,
  lastName: `Last${n}`,
  email: null,
  phone: null,
  npi: null,
  workerType: type,
  isActive: true,
  payrollFileNumber: file,
})

function mount() {
  const sent: { url: string; method: string; body: Record<string, unknown> }[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      const method = init?.method ?? 'GET'
      const json = (v: unknown) => Promise.resolve(new Response(JSON.stringify(v)))
      if (method !== 'GET') {
        sent.push({ url, method, body: JSON.parse(String(init?.body)) })
        return json(url.includes('clinician') ? CLINICIAN(1, 'W2', '77') : SETTING)
      }
      if (url.endsWith('/payroll-export-setting')) return json(SETTING)
      if (url.endsWith('/clinician'))
        return json([
          CLINICIAN(1, 'W2', null),
          CLINICIAN(2, 'W2', '2002'),
          CLINICIAN(3, 'Contractor1099', null),
        ])
      return json([])
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <ToastProvider>
        <PayrollSettings />
      </ToastProvider>
    </QueryClientProvider>,
  )
  return sent
}

describe('PayrollSettings', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('saves the company, the accounts and every code', async () => {
    const sent = mount()
    const user = userEvent.setup()
    const company = await screen.findByLabelText('ADP company code')
    expect(company).toHaveValue('NRF')

    await user.clear(company)
    await user.type(company, 'ab1')
    await user.clear(screen.getByLabelText('Code for Holiday hours'))
    await user.type(screen.getByLabelText('Code for Holiday hours'), 'HD')
    await user.click(screen.getByRole('button', { name: 'Save settings' }))

    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0].method).toBe('PUT')
    expect(sent[0].body).toEqual({
      companyCode: 'ab1',
      batchIdPrefix: 'TS',
      contractorAccount: '',
      expenseAccount: '',
      payFrequency: 'Unknown',
      payAnchorDate: null,
      codes: [
        { key: 'Rate:Holiday', code: 'HD' },
        { key: 'Expense:Mileage', code: 'MIL' },
      ],
    })
  })

  it('saves a pay schedule with the date it counts from', async () => {
    const sent = mount()
    const user = userEvent.setup()
    await user.selectOptions(await screen.findByLabelText('How often'), 'BiWeekly')
    await user.type(screen.getByLabelText('A pay date'), '2026-10-09')
    await user.click(screen.getByRole('button', { name: 'Save settings' }))

    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0].body).toMatchObject({ payFrequency: 'BiWeekly', payAnchorDate: '2026-10-09' })
  })

  it('lists only W-2 clinicians for file numbers and saves just the ones that changed', async () => {
    const sent = mount()
    const user = userEvent.setup()
    const first = await screen.findByLabelText('File number for First1 Last1')
    expect(screen.queryByLabelText('File number for First3 Last3')).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save file numbers (0)' })).toBeDisabled()

    await user.type(first, ' 5150 ')
    await user.click(screen.getByRole('button', { name: 'Save file numbers (1)' }))

    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0].url).toContain('/clinician/c1')
    expect(sent[0].body.payrollFileNumber).toBe('5150')
    expect(sent[0].body.firstName).toBe('First1')
  })
})
