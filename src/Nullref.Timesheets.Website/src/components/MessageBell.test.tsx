import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { MessageBell } from './MessageBell'

function mount(count: number) {
  vi.stubGlobal(
    'fetch',
    vi.fn().mockResolvedValue(new Response(JSON.stringify({ count }), { status: 200 })),
  )
  render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter>
        <MessageBell />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('MessageBell', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('names the unread count for screen readers', async () => {
    mount(3)
    expect(await screen.findByRole('link', { name: 'Messages, 3 unread' })).toHaveAttribute(
      'href',
      '/messages',
    )
  })

  it('is a plain link when everything is read', async () => {
    mount(0)
    expect(await screen.findByRole('link', { name: 'Messages' })).toBeInTheDocument()
  })
})
