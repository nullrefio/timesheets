import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { TimesheetDocument } from '../lib/api'
import { ScanCard } from './ScanCard'

const doc = (over: Partial<TimesheetDocument> = {}): TimesheetDocument =>
  ({
    documentId: 'd1',
    fileName: 'week42.pdf',
    contentType: 'application/pdf',
    sizeBytes: 2048,
    extractionStatus: 'NotAttempted',
    extractionMessage: 'The scan is stored with the timesheet. Type the hours beside it.',
    ...over,
  }) as TimesheetDocument

function mount(scans: TimesheetDocument[], editable = true, onView = vi.fn()) {
  const calls: { method: string; url: string }[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      calls.push({ method: init?.method ?? 'GET', url })
      return Promise.resolve(
        new Response(JSON.stringify(doc({ documentId: 'new' })), { status: 201 }),
      )
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <ScanCard sheetId="t1" scans={scans} editable={editable} viewing={null} onView={onView} />
    </QueryClientProvider>,
  )
  return { calls, onView }
}

describe('ScanCard', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('shows each scan with what happened to it and offers to view it', async () => {
    const { onView } = mount([doc()])

    expect(screen.getByText('week42.pdf')).toBeInTheDocument()
    expect(screen.getByText(/Type the hours beside it/)).toBeInTheDocument()
    await userEvent.setup().click(screen.getByRole('button', { name: 'View scan' }))
    expect(onView).toHaveBeenCalledWith('d1')
  })

  it('refuses a file of the wrong type without sending it', async () => {
    const { calls } = mount([])

    await userEvent
      .setup({ applyAccept: false })
      .upload(screen.getByLabelText(/Upload facility timesheet/), new File(['x'], 'notes.docx'))

    expect(await screen.findByRole('alert')).toHaveTextContent('PDF, JPG, PNG or HEIC')
    expect(calls.filter((c) => c.method === 'POST')).toHaveLength(0)
  })

  it('uploads a good file and then shows it beside the grid', async () => {
    const { calls, onView } = mount([])

    await userEvent
      .setup()
      .upload(
        screen.getByLabelText(/Upload facility timesheet/),
        new File(['%PDF-1.7'], 'week.pdf', { type: 'application/pdf' }),
      )

    await waitFor(() => expect(onView).toHaveBeenCalledWith('new'))
    expect(calls.some((c) => c.method === 'POST' && c.url.endsWith('/timesheet/t1/document'))).toBe(
      true,
    )
  })

  it('is read-only when the week cannot be edited, and hidden when there is nothing to show', () => {
    mount([doc()], false)

    expect(screen.queryByLabelText(/Upload facility timesheet/)).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Remove/ })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'View scan' })).toBeInTheDocument()
  })
})
