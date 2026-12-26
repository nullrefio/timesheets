import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from '../components/Toast'
import Credentials from './Credentials'

const saved: { blob: Blob; name: string }[] = []
vi.mock('../lib/download', () => ({
  saveBlob: (blob: Blob, name: string) => saved.push({ blob, name }),
}))

let permissions: string[] = []
vi.mock('../auth/auth', () => ({
  useAuth: () => ({ can: (...p: string[]) => p.some((x) => permissions.includes(x)), user: {} }),
}))

const TYPES = [
  { credentialTypeId: 't1', name: 'RN licence', requiresState: true, isActive: true },
  { credentialTypeId: 't2', name: 'BLS', requiresState: false, isActive: true },
]
const CLINICIAN = { clinicianId: 'c1', firstName: 'Casey', lastName: 'Nurse' }
const BLS = {
  credentialId: 'k1',
  clinicianId: 'c1',
  clinicianName: 'Casey Nurse',
  credentialTypeId: 't2',
  typeName: 'BLS',
  requiresState: false,
  expiresDate: '2026-11-03',
  daysToExpiry: 20,
  hasDocument: true,
  fileName: 'bls.pdf',
  verifiedByName: null,
}

const page = (items: unknown[]) => ({
  items,
  totalItems: items.length,
  pageNumber: 1,
  pageSize: 25,
  totalPages: 1,
  sortableFields: [],
  noCount: false,
  noCountLookAhead: 0,
  isLastPage: true,
})

function mount() {
  const sent: { url: string; method: string; body: unknown }[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      const method = init?.method ?? 'GET'
      if (method !== 'GET') {
        sent.push({
          url,
          method,
          body: typeof init?.body === 'string' ? JSON.parse(init.body) : null,
        })
        return Promise.resolve(new Response(JSON.stringify({ ...BLS, credentialId: 'new' })))
      }
      const json = (v: unknown) => Promise.resolve(new Response(JSON.stringify(v)))
      if (url.includes('/document')) return Promise.resolve(new Response('{}', { status: 404 }))
      if (url.includes('/credential/type')) return json(TYPES)
      if (url.includes('/credential/expiring')) return json(page([BLS]))
      if (url.includes('/credential/clinician/')) return json([BLS])
      if (url.includes('/clinician')) return json([CLINICIAN])
      return json([])
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <ToastProvider>
        <MemoryRouter>
          <Credentials />
        </MemoryRouter>
      </ToastProvider>
    </QueryClientProvider>,
  )
  return sent
}

afterEach(() => vi.unstubAllGlobals())

describe('Credentials', () => {
  it('shows a clinician their own credentials, how long they have left, and that nobody has checked them yet', async () => {
    permissions = ['TimesheetRecord']
    mount()

    expect(await screen.findByRole('heading', { name: 'My credentials' })).toBeInTheDocument()
    expect(await screen.findByText(/Expires in 20 days/)).toBeInTheDocument()
    expect(screen.getByText(/Waiting for the agency to check it/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Mark as checked' })).not.toBeInTheDocument()
  })

  it('adds a credential for the clinician, asking for the state only when the type needs one', async () => {
    permissions = ['TimesheetRecord']
    const sent = mount()
    const user = userEvent.setup()

    await screen.findByText(/Expires in 20 days/)
    expect(screen.queryByRole('form', { name: 'Add a credential' })).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Add credential' }))
    await screen.findByRole('form', { name: 'Add a credential' })
    expect(screen.queryByText(/Expires in 20 days/)).not.toBeInTheDocument()
    await user.selectOptions(screen.getByLabelText('Type'), 't2')
    expect(screen.queryByLabelText('State')).not.toBeInTheDocument()
    await user.selectOptions(screen.getByLabelText('Type'), 't1')
    await user.type(screen.getByLabelText('State'), 'il')
    await user.type(screen.getByLabelText('Expires'), '2028-01-31')
    await user.click(screen.getByRole('button', { name: 'Add credential' }))

    await waitFor(() => expect(sent).toHaveLength(1))
    // Saving returns to the list.
    await screen.findByText(/Expires in 20 days/)
    expect(screen.queryByRole('form', { name: 'Add a credential' })).not.toBeInTheDocument()
    expect(sent[0]).toMatchObject({
      url: expect.stringContaining('/credential/clinician/c1'),
      method: 'POST',
      body: { credentialTypeId: 't1', state: 'IL', expiresDate: '2028-01-31' },
    })
  })

  it('shows staff what is expiring and lets them mark a document as checked', async () => {
    permissions = ['ClinicianView', 'ClinicianManage']
    const sent = mount()
    const user = userEvent.setup()

    expect(await screen.findByRole('heading', { name: 'Credentials expiring' })).toBeInTheDocument()
    await user.click(await screen.findByRole('button', { name: 'Casey Nurse' }))
    // The clinician's credentials open in a dialog, not at the bottom of the page.
    const dialog = await screen.findByRole('dialog', { name: 'Credentials: Casey Nurse' })
    await user.click(await within(dialog).findByRole('button', { name: 'Mark as checked' }))

    await waitFor(() =>
      expect(sent.some((s) => s.url.endsWith('/credential/k1/verify'))).toBe(true),
    )
  })

  it('downloads a clearly labelled sample PDF when the credential has no file behind it', async () => {
    permissions = ['ClinicianView', 'ClinicianManage']
    saved.length = 0
    mount()
    const user = userEvent.setup()

    await user.click(await screen.findByRole('button', { name: 'Casey Nurse' }))
    const dialog = await screen.findByRole('dialog', { name: 'Credentials: Casey Nurse' })
    await user.click(await within(dialog).findByRole('button', { name: 'Download document' }))

    await waitFor(() => expect(saved).toHaveLength(1))
    expect(saved[0].name).toBe('sample-bls.pdf')
    expect(saved[0].blob.type).toBe('application/pdf')
  })

  it('does not offer staff without the manage right the edit, verify or add controls', async () => {
    permissions = ['ClinicianView']
    mount()
    const user = userEvent.setup()

    await user.click(await screen.findByRole('button', { name: 'Casey Nurse' }))

    await screen.findByText(/Credentials on file/)
    expect(screen.queryByRole('button', { name: 'Mark as checked' })).not.toBeInTheDocument()
    expect(screen.queryByRole('form', { name: 'Add a credential' })).not.toBeInTheDocument()
  })
})
