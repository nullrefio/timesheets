import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { CurrentUser, Message } from '../lib/api'
import { AuthProvider } from '../auth/auth'
import { pageOf } from '../test/pages'
import Messages from './Messages'

const ADMIN: CurrentUser = {
  userId: 'u1',
  email: 'admin@example.test',
  displayName: 'Ada',
  role: 'Admin',
  permissions: ['UserView'],
  facilityIds: [],
}
const CLINICIAN: CurrentUser = { ...ADMIN, role: 'Clinician', permissions: ['TimesheetRecord'] }

const msg = (id: string, over: Partial<Message> = {}): Message => ({
  messageId: id,
  kind: 'TimesheetApproved',
  channel: 'Email',
  recipientName: 'Ada',
  recipientAddress: 'a@example.test',
  subject: `Subject ${id}`,
  preview: `Preview ${id}`,
  createdUtc: '2026-10-05T08:00:00',
  readUtc: null,
  deliveryStatus: 'Stored',
  providerStatus: null,
  relatedEntityType: null,
  relatedEntityId: null,
  recipientUserId: 'u1',
  ...over,
})

function mount(user: CurrentUser, messages: Message[], at = '/messages', total?: number) {
  window.sessionStorage.setItem('timesheets:token', 'tok')
  const calls: string[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      const path = url.replace('/api/v1', '')
      calls.push(`${init?.method ?? 'GET'} ${path}`)
      const json = (body: unknown) => Promise.resolve(new Response(JSON.stringify(body)))
      if (path === '/auth/me') return json(user)
      if (path.startsWith('/message/m1/read')) return json(msg('m1', { readUtc: 'x' }))
      if (path.startsWith('/message/m')) {
        const id = path.split('/')[2]
        return json({
          ...msg(id),
          htmlBody: id === 'm1' ? '<p>Hello there</p>' : null,
          textBody: 'Plain words',
        })
      }
      if (path.startsWith('/message'))
        return json(pageOf(messages, { totalItems: total ?? messages.length }))
      return Promise.resolve(new Response('{}', { status: 404 }))
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <MemoryRouter initialEntries={[at]}>
        <AuthProvider>
          <Messages />
        </AuthProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )
  return calls
}

describe('Messages', () => {
  afterEach(() => {
    window.sessionStorage.clear()
    vi.unstubAllGlobals()
  })

  it('lists the inbox with unread markers and says so when it is empty', async () => {
    mount(CLINICIAN, [msg('m1'), msg('m2', { readUtc: '2026-10-05T09:00:00' })])
    const list = await screen.findByRole('list', { name: 'Messages' })
    expect(within(list).getAllByRole('listitem')).toHaveLength(2)
    expect(within(list).getAllByLabelText('Unread')).toHaveLength(1)
  })

  it('pages the inbox: shows where you are and asks the server for the next page', async () => {
    const calls = mount(CLINICIAN, [msg('m1'), msg('m2')], '/messages', 60)
    expect(await screen.findByText('Showing 1-25 of 60')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Next' }))
    await waitFor(() => expect(calls.some((c) => c.includes('PageNumber=2'))).toBe(true))
  })

  it('shows the empty state', async () => {
    mount(CLINICIAN, [])
    expect(await screen.findByText('No messages match.')).toBeInTheDocument()
  })

  it('opens a message in a sandboxed frame and marks it read', async () => {
    const calls = mount(CLINICIAN, [msg('m1')])
    await userEvent.click(await screen.findByRole('button', { name: /Subject m1/ }))
    const frame = await screen.findByTitle('Message body')
    expect(frame).toHaveAttribute('sandbox', 'allow-popups allow-popups-to-escape-sandbox')
    expect(frame.getAttribute('sandbox')).not.toMatch(/allow-scripts|allow-top-navigation/)
    expect(frame.getAttribute('srcdoc')).toContain('<p>Hello there</p>')
    expect(frame.getAttribute('srcdoc')).toContain('<base target="_blank">')
    await waitFor(() => expect(calls).toContain('PUT /message/m1/read'))
  })

  it('shows a text as a message bubble', async () => {
    mount(CLINICIAN, [msg('m2', { channel: 'Sms' })])
    await userEvent.click(await screen.findByRole('button', { name: /Subject m2/ }))
    expect(await screen.findByText('Plain words')).toHaveClass('bubble')
    expect(screen.queryByTitle('Message body')).not.toBeInTheDocument()
  })

  it('opens the message named in the link', async () => {
    mount(CLINICIAN, [msg('m1')], '/messages?m=m1')
    expect(await screen.findByTitle('Message body')).toBeInTheDocument()
  })

  it('only offers everyone’s messages to a role that may see users', async () => {
    mount(CLINICIAN, [])
    await screen.findByText('No messages match.')
    expect(screen.queryByRole('tab', { name: 'All messages' })).not.toBeInTheDocument()
  })

  it('lets an admin switch to everyone and does not mark those read', async () => {
    const calls = mount(ADMIN, [msg('m1', { recipientName: 'Dana Reyes', recipientUserId: 'u9' })])
    await userEvent.click(await screen.findByRole('tab', { name: 'All messages' }))
    await userEvent.click(await screen.findByRole('button', { name: /Subject m1/ }))
    expect(await screen.findByTitle('Message body')).toBeInTheDocument()
    expect(calls.some((c) => c.includes('AllRecipients=true'))).toBe(true)
    expect(calls).not.toContain('PUT /message/m1/read')
  })
})
