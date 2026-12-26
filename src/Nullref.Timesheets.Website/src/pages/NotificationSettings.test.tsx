import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { CurrentUser, Digest, NotificationSettings as Settings } from '../lib/api'
import { MemoryRouter } from 'react-router-dom'
import { AuthProvider } from '../auth/auth'
import { ToastProvider } from '../components/Toast'
import NotificationSettings from './NotificationSettings'

const SETTINGS: Settings = {
  phoneNumber: null,
  smsConsent: false,
  smsConsentUtc: null,
  consentText: 'I agree to receive texts. Message and data rates may apply. Reply STOP to opt out.',
  preferences: [
    {
      kind: 'ApprovalRequested',
      label: 'Timesheet to approve',
      description: 'A week is ready for you to approve.',
      emailOn: true,
      smsOn: false,
      emailLocked: false,
    },
    {
      kind: 'PasswordReset',
      label: 'Password reset',
      description: 'Sign-in and account security.',
      emailOn: true,
      smsOn: false,
      emailLocked: true,
    },
  ],
}

const DIGEST: Digest = {
  weekLabel: 'Oct 12-18',
  marginPeriodLabel: 'last 4 weeks',
  kpis: [
    { label: 'Billed', value: '$2,600.00' },
    { label: 'Clinician pay', value: '$2,000.00' },
  ],
  revenueAtRisk: [{ label: 'Approved, not invoiced', value: '$1,300.00 (1)' }],
  cashForecast: [],
  topMargin: [{ name: 'Lakeside', billed: '$2,600.00', margin: '$600.00', marginPercent: '23.1%' }],
  bottomMargin: [],
  credentials: [],
  overviewUrl: 'https://example.test/',
}

const user = (permissions: CurrentUser['permissions']): CurrentUser => ({
  userId: 'u1',
  email: 'ada@example.test',
  displayName: 'Ada',
  role: 'Admin',
  permissions,
  facilityIds: [],
})

function mount(permissions: CurrentUser['permissions'] = ['TimesheetView']) {
  window.sessionStorage.setItem('timesheets:token', 'tok')
  const digestCalls: string[] = []
  const puts: unknown[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      const path = url.replace('/api/v1', '')
      if (path === '/auth/me')
        return Promise.resolve(new Response(JSON.stringify(user(permissions))))
      if (path.startsWith('/digest')) {
        digestCalls.push(`${init?.method ?? 'GET'} ${path}`)
        return Promise.resolve(new Response(JSON.stringify(DIGEST)))
      }
      if (init?.method === 'PUT') {
        puts.push(JSON.parse(String(init.body)))
        return Promise.resolve(new Response(JSON.stringify(SETTINGS)))
      }
      return Promise.resolve(new Response(JSON.stringify(SETTINGS)))
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <MemoryRouter>
        <AuthProvider>
          <ToastProvider>
            <NotificationSettings />
          </ToastProvider>
        </AuthProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )
  return Object.assign(puts, { digestCalls })
}

describe('NotificationSettings', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('previews the digest on request and sends one now', async () => {
    const calls = mount()
    await userEvent.click(await screen.findByRole('button', { name: 'Preview' }))
    const preview = await screen.findByLabelText('Digest preview')
    expect(preview).toHaveTextContent('Week of Oct 12-18')
    expect(preview).toHaveTextContent('$2,600.00')
    expect(preview).toHaveTextContent('Best five facilities by margin (last 4 weeks)')
    expect(preview).not.toHaveTextContent('Weakest five')

    await userEvent.click(screen.getByRole('button', { name: 'Send me one now' }))
    expect(await screen.findByRole('status')).toHaveTextContent('on its way to ada@example.test')
    expect(calls.digestCalls).toEqual(['GET /digest', 'POST /digest/send'])
  })

  it('has no digest card for someone without timesheet access', async () => {
    const calls = mount(['AssignmentView'])
    await screen.findByLabelText('Timesheet to approve by text')
    expect(screen.queryByText('Weekly digest')).not.toBeInTheDocument()
    expect(calls.digestCalls).toEqual([])
  })

  it('keeps texts off until there is a number and consent, and locks security email on', async () => {
    mount()
    const text = await screen.findByLabelText('Timesheet to approve by text')
    expect(text).toBeDisabled()
    expect(screen.getByLabelText('Password reset by email')).toBeDisabled()
    expect(screen.getByLabelText('Password reset by email')).toBeChecked()

    await userEvent.type(screen.getByLabelText('Mobile number'), '(202) 555-0143')
    await userEvent.click(screen.getByRole('switch', { name: /I agree to receive texts/ }))
    expect(text).toBeEnabled()
  })

  it('saves the number, the consent and the choices', async () => {
    const puts = mount()
    await userEvent.type(await screen.findByLabelText('Mobile number'), '(202) 555-0143')
    await userEvent.click(screen.getByRole('switch', { name: /I agree to receive texts/ }))
    await userEvent.click(screen.getByLabelText('Timesheet to approve by text'))
    await userEvent.click(screen.getByRole('button', { name: 'Save settings' }))
    await waitFor(() => expect(puts).toHaveLength(1))
    expect(puts[0]).toMatchObject({
      phoneNumber: '(202) 555-0143',
      smsConsent: true,
      preferences: [
        { kind: 'ApprovalRequested', emailOn: true, smsOn: true },
        { kind: 'PasswordReset', emailOn: true, smsOn: false },
      ],
    })
    expect(await screen.findByRole('status')).toHaveTextContent('saved')
  })
})
