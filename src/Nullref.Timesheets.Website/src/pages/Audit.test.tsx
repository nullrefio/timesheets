import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { AuthProvider } from '../auth/auth'
import type { AuditEntry, CurrentUser } from '../lib/api'
import { entry } from '../test/audit'
import { pageOf } from '../test/pages'
import Audit from './Audit'

const saved: string[] = []
vi.mock('../lib/download', () => ({ saveBlob: (_b: Blob, name: string) => saved.push(name) }))

const ADMIN: CurrentUser = {
  userId: 'u1',
  email: 'admin@example.test',
  displayName: 'Ada',
  role: 'Admin',
  permissions: ['AuditView'],
  facilityIds: [],
}

function mount(items: AuditEntry[], total?: number, at = '/audit') {
  window.sessionStorage.setItem('timesheets:token', 'tok')
  const calls: string[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string) => {
      const path = url.replace('/api/v1', '')
      calls.push(path)
      if (path === '/auth/me') return Promise.resolve(new Response(JSON.stringify(ADMIN)))
      if (path.startsWith('/audit/export')) return Promise.resolve(new Response('csv'))
      if (path.startsWith('/audit'))
        return Promise.resolve(
          new Response(JSON.stringify(pageOf(items, { totalItems: total ?? items.length }))),
        )
      return Promise.resolve(new Response('{}', { status: 404 }))
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <MemoryRouter initialEntries={[at]}>
        <AuthProvider>
          <Audit />
        </AuthProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )
  return calls
}

const lastAudit = (calls: string[]) =>
  new URLSearchParams(
    calls
      .filter((c) => c.startsWith('/audit?'))
      .at(-1)!
      .split('?')[1],
  )

describe('Audit', () => {
  afterEach(() => {
    window.sessionStorage.clear()
    vi.unstubAllGlobals()
    saved.length = 0
  })

  it('lists the entries with the record each is about', async () => {
    mount([
      entry('e1'),
      entry('e2', { action: 'Invoice issued', entityKind: 'Invoice', entityId: 'i1', changes: [] }),
    ])

    const list = await screen.findByRole('list', { name: 'Audit trail' })
    expect(within(list).getAllByRole('listitem')).toHaveLength(2)
    expect(within(list).getByRole('link', { name: 'open' })).toHaveAttribute('href', '/invoices/i1')
  })

  it('asks the server for the kind of record, the kind of entry and the dates chosen, back on page 1', async () => {
    const calls = mount([entry('e1')], 80, '/audit?page=2')
    await screen.findByRole('list', { name: 'Audit trail' })

    await userEvent.selectOptions(screen.getByLabelText('Record'), 'Invoice')
    await userEvent.selectOptions(screen.getByLabelText('Kind of entry'), 'Payment')
    await userEvent.type(screen.getByLabelText('From'), '2026-10-01')

    await waitFor(() => {
      const q = lastAudit(calls)
      expect(q.get('EntityKind')).toBe('Invoice')
      expect(q.get('Source')).toBe('Payment')
      expect(q.get('From')).toBe('2026-10-01')
      expect(q.get('PageNumber')).toBe('1')
    })
  })

  it('refuses an end date before the start date and holds the download', async () => {
    mount([entry('e1')])
    await screen.findByRole('list', { name: 'Audit trail' })

    await userEvent.type(screen.getByLabelText('From'), '2026-10-05')
    await userEvent.type(screen.getByLabelText('To'), '2026-10-01')

    expect(await screen.findByText('The end date is before the start date.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Download CSV' })).toBeDisabled()
  })

  it('downloads the same filtered rows as a file, and says when the file is shorter than the trail', async () => {
    const calls = mount([entry('e1')], 12000)
    await screen.findByRole('list', { name: 'Audit trail' })
    expect(
      screen.getByText(/The download holds the newest 10,000 of 12,000 entries/),
    ).toBeInTheDocument()

    await userEvent.selectOptions(screen.getByLabelText('Record'), 'User')
    await userEvent.click(screen.getByRole('button', { name: 'Download CSV' }))

    await waitFor(() => expect(saved).toEqual(['audit-trail.csv']))
    const exported = calls.find((c) => c.startsWith('/audit/export'))!
    expect(new URLSearchParams(exported.split('?')[1]).get('EntityKind')).toBe('User')
  })

  it('says so when nothing matches', async () => {
    mount([])
    expect(await screen.findByText('No entries match.')).toBeInTheDocument()
  })
})
