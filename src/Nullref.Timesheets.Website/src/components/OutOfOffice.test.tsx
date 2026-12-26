import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { OutOfOffice } from './OutOfOffice'
import { ToastProvider } from './Toast'

function mount() {
  const sent: { url: string; method: string; body?: unknown }[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      const method = init?.method ?? 'GET'
      const json = (v: unknown) => Promise.resolve(new Response(JSON.stringify(v)))
      if (method !== 'GET') {
        sent.push({ url, method, body: init?.body ? JSON.parse(String(init.body)) : undefined })
        return method === 'DELETE' ? Promise.resolve(new Response(null, { status: 204 })) : json({})
      }
      if (url.endsWith('/delegation/candidate'))
        return json([{ appUserId: 'u2', displayName: 'Dana Backup' }])
      if (url.endsWith('/delegation'))
        return json([
          {
            delegationId: 'd1',
            fromUserId: 'me',
            fromName: 'Me',
            toUserId: 'u2',
            toName: 'Dana Backup',
            facilityId: null,
            facilityName: null,
            startDate: '2026-11-02',
            endDate: '2026-11-06',
            isInEffect: false,
            isMine: true,
          },
        ])
      if (url.endsWith('/facility')) return json([{ facilityId: 'f1', name: 'Lakeside' }])
      return json([])
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <ToastProvider>
        <OutOfOffice />
      </ToastProvider>
    </QueryClientProvider>,
  )
  return sent
}

describe('OutOfOffice', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('lists a hand-over and ends it', async () => {
    const sent = mount()
    expect(await screen.findByText(/Dana Backup covers all your facilities/)).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'End hand-over to Dana Backup' }))

    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0]).toMatchObject({
      method: 'DELETE',
      url: expect.stringContaining('/delegation/d1'),
    })
  })

  it('sets a new one for a facility and dates', async () => {
    const sent = mount()
    const user = userEvent.setup()
    await screen.findByRole('option', { name: 'Dana Backup' })

    await user.selectOptions(screen.getByLabelText('Covered by'), 'u2')
    await user.selectOptions(screen.getByLabelText('Where'), 'f1')
    await user.clear(screen.getByLabelText('First day'))
    await user.type(screen.getByLabelText('First day'), '2026-12-01')
    await user.clear(screen.getByLabelText('Last day'))
    await user.type(screen.getByLabelText('Last day'), '2026-12-05')
    await user.click(screen.getByRole('button', { name: 'Set out of office' }))

    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0].body).toEqual({
      toUserId: 'u2',
      facilityId: 'f1',
      startDate: '2026-12-01',
      endDate: '2026-12-05',
    })
  })
})
