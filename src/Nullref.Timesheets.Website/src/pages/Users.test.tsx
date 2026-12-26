import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { User } from '../lib/api'
import { ToastProvider } from '../components/Toast'
import { pageOf } from '../test/pages'
import Users from './Users'

vi.mock('../auth/auth', () => ({
  useAuth: () => ({ can: () => true, user: { userId: 'me' } }),
}))

const user = (over: Partial<User>): User => ({
  userId: 'u',
  email: 'u@example.test',
  displayName: 'U',
  role: 'Billing',
  isActive: true,
  status: 'Active',
  lastLoginUtc: null,
  lockedUntilUtc: null,
  facilityIds: [],
  ...over,
})

const USERS: User[] = [
  user({ userId: 'me', displayName: 'Me Admin', email: 'me@example.test', role: 'Admin' }),
  user({
    userId: 'inv',
    displayName: 'Ida Invited',
    email: 'ida@example.test',
    status: 'Invited',
    isActive: true,
  }),
  user({
    userId: 'lk',
    displayName: 'Lou Locked',
    email: 'lou@example.test',
    status: 'Locked',
    lockedUntilUtc: '2030-01-01T00:00:00Z',
  }),
]

function mount(all: User[] = USERS) {
  const calls: string[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      calls.push(`${init?.method ?? 'GET'} ${url}`)
      if (url.includes('/facility')) return Promise.resolve(new Response('[]'))
      if (init?.method && init.method !== 'GET')
        return Promise.resolve(new Response(null, { status: 204 }))
      // The server filters and pages; the stub does the same with the query it was sent.
      const query = new URL(url, 'http://x').searchParams
      const status = query.get('Status')
      const search = query.get('Search')?.toLowerCase()
      const page = Number(query.get('PageNumber') ?? 1)
      const size = Number(query.get('PageSize') ?? 25)
      const found = all.filter(
        (u) =>
          (!status || u.status === status) &&
          (!search ||
            u.displayName.toLowerCase().includes(search) ||
            u.email.toLowerCase().includes(search)),
      )
      return Promise.resolve(
        new Response(
          JSON.stringify(
            pageOf(found.slice((page - 1) * size, page * size), {
              pageNumber: page,
              pageSize: size,
              totalItems: found.length,
              sortableFields: ['displayName', 'role', 'lastLoginUtc'],
            }),
          ),
        ),
      )
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <MemoryRouter>
        <ToastProvider>
          <Users />
        </ToastProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )
  return calls
}

describe('Users', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('shows each status with the actions that fit it', async () => {
    mount()
    const invited = (await screen.findByText('Ida Invited')).closest('tr')!
    expect(within(invited).getByRole('button', { name: 'Resend invite' })).toBeInTheDocument()
    expect(within(invited).getByRole('button', { name: 'Revoke invite' })).toBeInTheDocument()
    const locked = screen.getByText('Lou Locked').closest('tr')!
    expect(within(locked).getByRole('button', { name: 'Unlock' })).toBeInTheDocument()
    const self = screen.getByText('Me Admin').closest('tr')!
    expect(within(self).queryByRole('button', { name: 'Deactivate' })).not.toBeInTheDocument()
  })

  it('filters by status and by search', async () => {
    mount()
    await screen.findByText('Ida Invited')
    await userEvent.selectOptions(screen.getByLabelText('Status'), 'Locked')
    expect(screen.queryByText('Ida Invited')).not.toBeInTheDocument()
    expect(screen.getByText('Lou Locked')).toBeInTheDocument()
    await userEvent.selectOptions(screen.getByLabelText('Status'), '')
    await userEvent.type(screen.getByLabelText('Search'), 'ida@')
    await waitFor(() => expect(screen.queryByText('Lou Locked')).not.toBeInTheDocument())
    expect(screen.getByText('Ida Invited')).toBeInTheDocument()
  })

  it('pages through a long list and sorts from the column headings', async () => {
    const many = Array.from({ length: 60 }, (_, i) =>
      user({
        userId: `p${i}`,
        displayName: `Person ${String(i).padStart(2, '0')}`,
        email: `p${i}@example.test`,
      }),
    )
    const calls = mount(many)
    expect(await screen.findByText('Showing 1-25 of 60')).toBeInTheDocument()
    expect(screen.getByText('Person 00')).toBeInTheDocument()
    expect(screen.queryByText('Person 30')).not.toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Next' }))
    expect(await screen.findByText('Showing 26-50 of 60')).toBeInTheDocument()
    expect(screen.getByText('Person 30')).toBeInTheDocument()
    expect(calls.some((c) => c.includes('PageNumber=2'))).toBe(true)

    await userEvent.click(screen.getByRole('button', { name: /Role/ }))
    await waitFor(() => expect(calls.some((c) => c.includes('Order=role'))).toBe(true))
  })

  it('unlocks someone', async () => {
    const calls = mount()
    const locked = (await screen.findByText('Lou Locked')).closest('tr')!
    await userEvent.click(within(locked).getByRole('button', { name: 'Unlock' }))
    await screen.findByText(/can sign in again/)
    expect(calls.some((c) => c.startsWith('POST') && c.endsWith('/user/lk/unlock'))).toBe(true)
  })

  it('invites by email without asking for a password', async () => {
    const calls = mount()
    await userEvent.click(await screen.findByRole('button', { name: 'Invite user' }))
    expect(screen.queryByLabelText('Password')).not.toBeInTheDocument()
    await userEvent.type(screen.getByLabelText('Email'), 'new@example.test')
    await userEvent.type(screen.getByLabelText('Name'), 'New Person')
    await userEvent.click(screen.getByRole('button', { name: 'Send invitation' }))
    await screen.findByText(/invitation is on its way to new@example.test/)
    expect(calls.some((c) => c.startsWith('POST') && c.endsWith('/user'))).toBe(true)
  })
})
