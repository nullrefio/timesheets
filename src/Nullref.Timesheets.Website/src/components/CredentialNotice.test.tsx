import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { Timesheet } from '../lib/api'
import { CredentialNotice } from './CredentialNotice'

let permissions: string[] = []
vi.mock('../auth/auth', () => ({
  useAuth: () => ({ can: (...p: string[]) => p.some((x) => permissions.includes(x)), user: {} }),
}))

const ISSUE = {
  credentialTypeId: 't1',
  credentialType: 'RN licence',
  date: '2026-10-08',
  kind: 'Expired',
  message: 'RN licence expired on 2026-10-07, so the shift on 2026-10-08 is not covered.',
}

function sheet(patch: Partial<Timesheet>): Timesheet {
  return {
    timesheetId: 'ts1',
    isEditable: true,
    credentialGate: 'Block',
    credentialGateOverridden: false,
    credentialIssues: [ISSUE],
    ...patch,
  } as Timesheet
}

function mount(s: Timesheet) {
  const sent: { url: string; body: unknown }[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      sent.push({ url, body: JSON.parse(String(init?.body ?? 'null')) })
      return Promise.resolve(new Response(JSON.stringify([ISSUE])))
    }),
  )
  render(
    <QueryClientProvider client={new QueryClient()}>
      <CredentialNotice sheet={s} />
    </QueryClientProvider>,
  )
  return sent
}

afterEach(() => vi.unstubAllGlobals())

describe('CredentialNotice', () => {
  it('renders nothing when every credential is in order', () => {
    permissions = []
    mount(sheet({ credentialIssues: [] }))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('names the credential and the day, and tells a clinician how to get unblocked', () => {
    permissions = ['TimesheetRecord']
    mount(sheet({}))

    expect(screen.getByText(/Credentials hold this timesheet/)).toBeInTheDocument()
    expect(screen.getByText(/RN licence expired on 2026-10-07/)).toBeInTheDocument()
    expect(screen.getByText(/ask the agency to clear it/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Clear for submission' })).not.toBeInTheDocument()
  })

  it('only warns when the facility accepts the gap', () => {
    permissions = []
    mount(sheet({ credentialGate: 'Warn' }))

    expect(screen.getByText(/Credentials need attention/)).toBeInTheDocument()
    expect(screen.getByText(/its approver will see this note/)).toBeInTheDocument()
  })

  it('lets staff with the right clear the gate, with a reason of at least five characters', async () => {
    permissions = ['CredentialOverride']
    const sent = mount(sheet({}))
    const user = userEvent.setup()

    await user.click(screen.getByRole('button', { name: 'Clear for submission' }))
    const confirm = screen.getAllByRole('button', { name: 'Clear for submission' }).at(-1)!
    expect(confirm).toBeDisabled()
    await user.type(screen.getByLabelText('Reason'), 'Renewal confirmed by phone')
    await user.click(confirm)

    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0]).toEqual({
      url: expect.stringContaining('/credential/override/ts1'),
      body: { reason: 'Renewal confirmed by phone' },
    })
  })
})
