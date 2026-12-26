import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { CurrentUser } from '../lib/api'
import { AuthProvider } from './auth'
import { RequirePermission } from './RequirePermission'

const USER: CurrentUser = {
  userId: '1',
  email: 'a@b.c',
  displayName: 'Ada',
  role: 'Clinician',
  permissions: ['TimesheetRecord'],
  facilityIds: [],
}

function mount(signedIn: boolean, any: Parameters<typeof RequirePermission>[0]['any']) {
  if (signedIn) window.sessionStorage.setItem('timesheets:token', 'tok')
  vi.stubGlobal(
    'fetch',
    vi.fn().mockResolvedValue(new Response(JSON.stringify(USER), { status: 200 })),
  )
  return render(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter initialEntries={['/secret']}>
        <AuthProvider>
          <Routes>
            <Route path="/login" element={<p>sign-in page</p>} />
            <Route
              path="/secret"
              element={
                <RequirePermission any={any}>
                  <p>secret content</p>
                </RequirePermission>
              }
            />
          </Routes>
        </AuthProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('RequirePermission', () => {
  afterEach(() => {
    window.sessionStorage.clear()
    vi.unstubAllGlobals()
  })

  it('sends a signed-out visitor to sign-in', async () => {
    mount(false, ['TimesheetRecord'])
    expect(await screen.findByText('sign-in page')).toBeTruthy()
  })

  it('shows the page when the role holds any listed permission', async () => {
    mount(true, ['TimesheetApprove', 'TimesheetRecord'])
    expect(await screen.findByText('secret content')).toBeTruthy()
  })

  it('explains instead of showing a blank page when the role lacks the permission', async () => {
    mount(true, ['InvoiceManage'])
    expect(await screen.findByText('Not available for your role')).toBeTruthy()
    expect(screen.queryByText('secret content')).toBeNull()
  })
})
