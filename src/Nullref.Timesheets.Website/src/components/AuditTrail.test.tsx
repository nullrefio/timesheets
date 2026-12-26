import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { entry } from '../test/audit'
import { pageOf } from '../test/pages'
import { AuditEntryItem, AuditPanel } from './AuditTrail'

function mountPanel(items = [entry('e1'), entry('e2', { action: 'Invoice issued', changes: [] })]) {
  window.sessionStorage.setItem('timesheets:token', 'tok')
  const calls: string[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string) => {
      calls.push(url.replace('/api/v1', ''))
      return Promise.resolve(new Response(JSON.stringify(pageOf(items))))
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <MemoryRouter>
        <AuditPanel kind="Assignment" id="a1" />
      </MemoryRouter>
    </QueryClientProvider>,
  )
  return calls
}

describe('AuditEntryItem', () => {
  it('shows what happened, who did it from where, and the change as a before and after table', () => {
    render(
      <MemoryRouter>
        <ul>
          <AuditEntryItem entry={entry('e1')} />
        </ul>
      </MemoryRouter>,
    )

    expect(screen.getByText('Rate card changed')).toBeInTheDocument()
    expect(screen.getByText(/Ada Admin \(Admin\) from 203\.0\.113\.7/)).toBeInTheDocument()
    const table = screen.getByRole('table', { name: 'Changes: Rate card changed' })
    expect(within(table).getByRole('cell', { name: '70.00' })).toBeInTheDocument()
    expect(within(table).getByRole('cell', { name: '72.50' })).toBeInTheDocument()
  })

  it('names the record and links to it when asked to, and draws no table for an event with no edit', () => {
    render(
      <MemoryRouter>
        <ul>
          <AuditEntryItem
            showRecord
            entry={entry('e2', {
              entityKind: 'Invoice',
              entityId: 'i9',
              changes: [],
              actorRole: null,
              ipAddress: null,
            })}
          />
        </ul>
      </MemoryRouter>,
    )

    expect(screen.getByRole('link', { name: 'open' })).toHaveAttribute('href', '/invoices/i9')
    expect(screen.queryByRole('table')).toBeNull()
    expect(screen.getByText(/on invoice/)).toBeInTheDocument()
  })
})

describe('AuditPanel', () => {
  afterEach(() => {
    window.sessionStorage.clear()
    vi.unstubAllGlobals()
  })

  it('reads nothing until it is opened, then asks for the trail of that record', async () => {
    const calls = mountPanel()
    expect(calls).toHaveLength(0)

    await userEvent.click(screen.getByRole('button', { name: 'Show' }))

    const list = await screen.findByRole('list', { name: 'Audit trail' })
    expect(within(list).getAllByRole('listitem')).toHaveLength(2)
    await waitFor(() => expect(calls.some((c) => c.startsWith('/audit?'))).toBe(true))
    const url = new URLSearchParams(calls.find((c) => c.startsWith('/audit?'))!.split('?')[1])
    expect(url.get('EntityKind')).toBe('Assignment')
    expect(url.get('EntityId')).toBe('a1')
    expect(screen.getByRole('button', { name: 'Hide' })).toHaveAttribute('aria-expanded', 'true')
  })

  it('says so when nothing has been recorded', async () => {
    mountPanel([])
    await userEvent.click(screen.getByRole('button', { name: 'Show' }))
    expect(await screen.findByText('Nothing has been recorded yet.')).toBeInTheDocument()
  })
})
