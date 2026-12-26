import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { AcceptInvite, ForgotPassword, ResetPassword, SignInLink } from './AccountLinks'

const adoptToken = vi.fn(() => Promise.resolve())
vi.mock('../auth/auth', () => ({ useAuth: () => ({ adoptToken }) }))

const json = (body: unknown, status = 200) =>
  Promise.resolve(new Response(JSON.stringify(body), { status }))

function mount(path: string, element: React.ReactNode, route: string) {
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route path={route} element={element} />
          <Route path="/" element={<p>home</p>} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('account link pages', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
    adoptToken.mockClear()
  })

  it('forgot password gives the same answer for any address', async () => {
    const fetchMock = vi.fn(() => Promise.resolve(new Response(null, { status: 202 })))
    vi.stubGlobal('fetch', fetchMock)
    mount('/forgot-password', <ForgotPassword />, '/forgot-password')
    await userEvent.type(screen.getByLabelText('Email'), 'nobody@example.test')
    await userEvent.click(screen.getByRole('button', { name: 'Send the link' }))
    expect(await screen.findByRole('status')).toHaveTextContent(
      'If nobody@example.test has an account',
    )
  })

  it('reset password checks the two boxes match, then signs the person in', async () => {
    const fetchMock = vi.fn((_url: string, init?: RequestInit) =>
      init?.method === 'POST'
        ? json({ accessToken: 'new-token', expiresUtc: '2030-01-01T00:00:00Z' })
        : json({ email: 'a@example.test', displayName: 'Ada', role: 'Billing' }),
    )
    vi.stubGlobal('fetch', fetchMock)
    mount('/reset-password/abc', <ResetPassword />, '/reset-password/:token')
    await userEvent.type(await screen.findByLabelText('New password'), 'longenough1')
    await userEvent.type(screen.getByLabelText('Type it again'), 'different123')
    await userEvent.click(screen.getByRole('button', { name: 'Save and sign in' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('not the same')
    expect(adoptToken).not.toHaveBeenCalled()

    await userEvent.clear(screen.getByLabelText('Type it again'))
    await userEvent.type(screen.getByLabelText('Type it again'), 'longenough1')
    await userEvent.click(screen.getByRole('button', { name: 'Save and sign in' }))
    await waitFor(() => expect(adoptToken).toHaveBeenCalledWith('new-token'))
    expect(await screen.findByText('home')).toBeInTheDocument()
  })

  it('an unknown or used link says so without saying why', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(() => json({ status: 404, title: 'Not found', traceId: 'x' }, 404)),
    )
    mount('/invite/zzz', <AcceptInvite />, '/invite/:token')
    expect(
      await screen.findByText('This link is not valid or has already been used'),
    ).toBeInTheDocument()
  })

  it('an invitation welcomes the person by name', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(() => json({ email: 'i@example.test', displayName: 'Ida', role: 'Approver' })),
    )
    mount('/invite/ok', <AcceptInvite />, '/invite/:token')
    expect(await screen.findByRole('heading', { name: 'Welcome, Ida' })).toBeInTheDocument()
  })

  it('a sign-in link only signs in when the button is pressed', async () => {
    const fetchMock = vi.fn(() =>
      json({ accessToken: 'link-token', expiresUtc: '2030-01-01T00:00:00Z' }),
    )
    vi.stubGlobal('fetch', fetchMock)
    mount('/sign-in-link/t', <SignInLink />, '/sign-in-link/:token')
    expect(fetchMock).not.toHaveBeenCalled()
    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }))
    await waitFor(() => expect(adoptToken).toHaveBeenCalledWith('link-token'))
  })
})
