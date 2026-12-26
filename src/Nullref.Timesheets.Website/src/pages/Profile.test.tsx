import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from '../components/Toast'
import Profile from './Profile'

const adoptToken = vi.fn(() => Promise.resolve())
vi.mock('../auth/auth', () => ({
  useAuth: () => ({
    adoptToken,
    user: { userId: 'me', email: 'me@example.test', displayName: 'Me', role: 'Billing' },
  }),
}))

describe('Profile', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
    adoptToken.mockClear()
  })

  it('keeps this session signed in after a password change', async () => {
    const bodies: unknown[] = []
    vi.stubGlobal(
      'fetch',
      vi.fn((_u: string, init?: RequestInit) => {
        bodies.push(init?.body ? JSON.parse(String(init.body)) : null)
        return Promise.resolve(
          new Response(
            JSON.stringify({ accessToken: 'fresh', expiresUtc: '2030-01-01T00:00:00Z' }),
          ),
        )
      }),
    )
    render(
      <QueryClientProvider client={new QueryClient()}>
        <ToastProvider>
          <MemoryRouter>
            <Profile />
          </MemoryRouter>
        </ToastProvider>
      </QueryClientProvider>,
    )
    expect(screen.queryByLabelText('Current password')).not.toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Change password' }))
    await userEvent.type(screen.getByLabelText('Current password'), 'oldpassword1')
    await userEvent.type(screen.getByLabelText('New password'), 'brandnew123')
    await userEvent.type(screen.getByLabelText('Type it again'), 'brandnew123')
    await userEvent.click(screen.getByRole('button', { name: 'Save new password' }))
    await waitFor(() => expect(adoptToken).toHaveBeenCalledWith('fresh'))
    expect(bodies[0]).toEqual({ currentPassword: 'oldpassword1', newPassword: 'brandnew123' })
  })
})
