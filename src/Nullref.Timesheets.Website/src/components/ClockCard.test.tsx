import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { ClockStatus } from '../lib/api'
import { ClockCard } from './ClockCard'
import { ToastContext } from './toastContext'

const status = (over: Partial<ClockStatus> = {}): ClockStatus =>
  ({
    isClockedIn: false,
    onBreak: false,
    breakMinutes: 0,
    choices: [{ assignmentId: 'a1', facilityName: 'Lakeside', title: 'Locum RN' }],
    ...over,
  }) as ClockStatus

const clockedIn = (over: Partial<ClockStatus> = {}) =>
  status({
    isClockedIn: true,
    assignmentId: 'a1',
    facilityName: 'Lakeside',
    clockedInUtc: new Date(Date.now() - 3_725_000).toISOString().slice(0, 19),
    clockedInLocal: '2026-10-14T07:00:00',
    locationStatus: 'NotShared',
    ...over,
  })

function mount(initial: ClockStatus, onPunch?: (body: Record<string, unknown>) => ClockStatus) {
  const punches: Record<string, unknown>[] = []
  const toasts: string[] = []
  let current = initial
  vi.stubGlobal(
    'fetch',
    vi.fn((_url: string, init?: RequestInit) => {
      if (init?.method === 'POST') {
        const body = JSON.parse(String(init.body)) as Record<string, unknown>
        punches.push(body)
        if (onPunch) current = onPunch(body)
      }
      if (init?.method === 'DELETE') current = status()
      return Promise.resolve(new Response(JSON.stringify(current)))
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <ToastContext.Provider value={{ show: (t: string) => toasts.push(t) }}>
        <ClockCard />
      </ToastContext.Provider>
    </QueryClientProvider>,
  )
  return { punches, toasts }
}

function stubPosition(position: 'granted' | 'denied') {
  vi.stubGlobal('navigator', {
    geolocation: {
      getCurrentPosition: (ok: (p: unknown) => void, fail: () => void) =>
        position === 'granted'
          ? ok({ coords: { latitude: 41.8781, longitude: -87.6298, accuracy: 20 } })
          : fail(),
    },
  })
}

describe('ClockCard', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('shows nothing when there is no assignment to clock in to', async () => {
    mount(status({ choices: [] }))
    await waitFor(() => expect(fetch).toHaveBeenCalled())
    await waitFor(() =>
      expect(screen.queryByText('Loading the time clock...')).not.toBeInTheDocument(),
    )
    expect(screen.queryByRole('button', { name: 'Clock in' })).not.toBeInTheDocument()
  })

  it('clocks in with the position the browser gives', async () => {
    stubPosition('granted')
    const { punches } = mount(status(), () => clockedIn())
    await userEvent.click(await screen.findByRole('button', { name: 'Clock in' }))

    await waitFor(() => expect(punches).toHaveLength(1))
    expect(punches[0]).toEqual({
      kind: 'ClockIn',
      assignmentId: 'a1',
      latitude: 41.8781,
      longitude: -87.6298,
      accuracyMeters: 20,
    })
    expect(await screen.findByRole('button', { name: 'Clock out' })).toBeInTheDocument()
  })

  it('clocks in without a position when the person declines', async () => {
    stubPosition('denied')
    const { punches } = mount(status(), () => clockedIn())
    await userEvent.click(await screen.findByRole('button', { name: 'Clock in' }))

    await waitFor(() => expect(punches).toHaveLength(1))
    expect(punches[0]).toEqual({ kind: 'ClockIn', assignmentId: 'a1' })
  })

  it('makes the person choose when there are two assignments today', async () => {
    stubPosition('denied')
    const two = status({
      choices: [
        { assignmentId: 'a1', facilityName: 'Lakeside', title: 'Locum RN' },
        { assignmentId: 'a2', facilityName: 'Harbor', title: null },
      ],
    })
    const { punches } = mount(two, () => clockedIn({ assignmentId: 'a2', facilityName: 'Harbor' }))
    const button = await screen.findByRole('button', { name: 'Clock in' })
    expect(button).toBeDisabled()

    await userEvent.selectOptions(screen.getByLabelText('Assignment'), 'a2')
    expect(button).toBeEnabled()
    await userEvent.click(button)

    await waitFor(() => expect(punches).toHaveLength(1))
    expect(punches[0]).toMatchObject({ kind: 'ClockIn', assignmentId: 'a2' })
  })

  it('shows the running timer and the place while clocked in', async () => {
    mount(clockedIn())
    expect(await screen.findByText(/Clocked in at/)).toHaveTextContent('Lakeside since 7:00 AM')
    expect(screen.getByRole('timer', { name: 'Time clocked in' })).toHaveTextContent(/^1:02:0\d$/)
    expect(screen.getByText('Location not shared')).toBeInTheDocument()
  })

  it('says so when the clock-in was outside the facility area', async () => {
    mount(clockedIn({ locationStatus: 'Outside' }))
    expect(await screen.findByText(/clocked in outside the facility area/)).toBeInTheDocument()
  })

  it('starts and ends a break', async () => {
    stubPosition('denied')
    const { punches } = mount(clockedIn(), (b) =>
      b.kind === 'BreakStart' ? clockedIn({ onBreak: true }) : clockedIn(),
    )
    await userEvent.click(await screen.findByRole('button', { name: 'Start break' }))
    expect(await screen.findByText('On a break. It is not paid.')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'End break' }))
    await waitFor(() => expect(punches.map((p) => p.kind)).toEqual(['BreakStart', 'BreakEnd']))
    expect(punches[0]).not.toHaveProperty('assignmentId')
  })

  it('clocks out and tells the person the shift that was saved', async () => {
    stubPosition('denied')
    const entry = {
      shiftEntryId: 'e1',
      timesheetId: 't1',
      start: '2026-10-14T07:00:00',
      end: '2026-10-14T15:30:00',
      unpaidBreakMinutes: 30,
      paidMinutes: 480,
    }
    const { toasts } = mount(clockedIn(), () =>
      status({ shiftEntry: entry } as Partial<ClockStatus>),
    )
    await userEvent.click(await screen.findByRole('button', { name: 'Clock out' }))

    await waitFor(() => expect(toasts).toEqual(['Shift saved: 7:00 AM to 3:30 PM, 8h paid.']))
  })

  it('offers to discard a session that is more than a day old, and cannot clock it out', async () => {
    mount(
      clockedIn({ clockedInUtc: new Date(Date.now() - 30 * 3600_000).toISOString().slice(0, 19) }),
    )
    expect(await screen.findByRole('alert')).toHaveTextContent('more than 24 hours old')
    expect(screen.queryByRole('button', { name: 'Clock out' })).not.toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Discard this session' }))
    expect(screen.getByRole('dialog')).toHaveTextContent('no shift is created')
  })

  it("shows the server's refusal", async () => {
    stubPosition('denied')
    vi.stubGlobal(
      'fetch',
      vi.fn((_url: string, init?: RequestInit) =>
        Promise.resolve(
          init?.method === 'POST'
            ? new Response(
                JSON.stringify({
                  title: 'Validation failed',
                  errors: { Kind: ['You are already clocked in. Clock out first.'] },
                }),
                { status: 422 },
              )
            : new Response(JSON.stringify(status())),
        ),
      ),
    )
    render(
      <QueryClientProvider
        client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
      >
        <ToastContext.Provider value={{ show: () => {} }}>
          <ClockCard />
        </ToastContext.Provider>
      </QueryClientProvider>,
    )
    await userEvent.click(await screen.findByRole('button', { name: 'Clock in' }))
    expect(await screen.findByRole('alert')).toBeInTheDocument()
  })
})
