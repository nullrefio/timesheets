import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from '../components/Toast'
import CredentialSettings from './CredentialSettings'

vi.mock('../auth/auth', () => ({ useAuth: () => ({ can: () => true, user: {} }) }))

const TYPES = [
  { credentialTypeId: 't1', name: 'RN licence', requiresState: true, isActive: true },
  { credentialTypeId: 't2', name: 'BLS', requiresState: false, isActive: true },
]

function mount() {
  const sent: { url: string; method: string; body: unknown }[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      const method = init?.method ?? 'GET'
      const json = (v: unknown) => Promise.resolve(new Response(JSON.stringify(v)))
      if (method !== 'GET') {
        sent.push({ url, method, body: JSON.parse(String(init?.body)) })
        return json({ required: [], inherited: [], credentialGate: 'Warn' })
      }
      if (url.includes('/credential/type')) return json(TYPES)
      if (url.includes('/requirement/facility/'))
        return json({ required: [TYPES[1]], inherited: [], credentialGate: 'Block' })
      if (url.includes('/requirement/assignment/'))
        return json({ required: [], inherited: [TYPES[1]], credentialGate: null })
      if (url.includes('/facility')) return json([{ facilityId: 'f1', name: 'Lakeside' }])
      if (url.includes('/assignment'))
        return json({
          items: [{ assignmentId: 'a1', clinicianName: 'Casey Nurse', facilityName: 'Lakeside' }],
          totalItems: 1,
          pageNumber: 1,
          pageSize: 100,
          totalPages: 1,
        })
      return json([])
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <ToastProvider>
        <CredentialSettings />
      </ToastProvider>
    </QueryClientProvider>,
  )
  return sent
}

afterEach(() => vi.unstubAllGlobals())

describe('CredentialSettings', () => {
  it('lists the credential types', async () => {
    mount()
    expect(await screen.findByRole('cell', { name: 'RN licence' })).toBeInTheDocument()
    expect(screen.getByRole('cell', { name: 'BLS' })).toBeInTheDocument()
  })

  it('saves what a facility requires and whether a gap blocks or only warns', async () => {
    const sent = mount()
    const user = userEvent.setup()

    await screen.findByRole('cell', { name: 'BLS' })
    const facility = screen.getAllByLabelText('Facility')[0]
    await user.selectOptions(facility, 'f1')
    const form = await screen.findByRole('form', { name: 'Facility credential requirements' })
    expect(await screen.findByLabelText('BLS', { selector: 'input' })).toBeChecked()
    await user.click(screen.getAllByLabelText('RN licence', { selector: 'input' })[0])
    await user.selectOptions(screen.getByLabelText(/When a credential is missing/), 'Warn')
    await user.click(screen.getAllByRole('button', { name: 'Save requirements' })[0])

    await waitFor(() => expect(sent).toHaveLength(1))
    expect(form).toBeInTheDocument()
    expect(sent[0]).toMatchObject({
      url: expect.stringContaining('/requirement/facility/f1'),
      method: 'PUT',
      body: { credentialTypeIds: ['t2', 't1'], credentialGate: 'Warn' },
    })
  })

  it("shows an assignment the facility's requirements it also has to meet", async () => {
    mount()
    const user = userEvent.setup()

    await screen.findByRole('cell', { name: 'BLS' })
    await user.selectOptions(screen.getByLabelText('Assignment'), 'a1')

    expect(await screen.findByText(/Also required by the facility: BLS/)).toBeInTheDocument()
  })
})
