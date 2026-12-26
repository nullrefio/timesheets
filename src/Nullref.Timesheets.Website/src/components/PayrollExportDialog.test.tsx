import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { PayrollExportDialog } from './PayrollExportDialog'

const saved = vi.hoisted(() => ({ names: [] as string[] }))
vi.mock('../lib/download', () => ({ saveBlob: (_b: Blob, name: string) => saved.names.push(name) }))

const LAYOUTS = [
  { key: 'Generic', displayName: 'Generic CSV', description: 'Every line.', workerType: 'Unknown' },
  {
    key: 'AdpWorkforceNow',
    displayName: 'ADP Workforce Now',
    description: 'W-2 only.',
    workerType: 'W2',
  },
]

const preview = (layout: string) =>
  layout === 'AdpWorkforceNow'
    ? {
        layout,
        fileName: 'PRNRFEPI.csv',
        columns: ['Co Code', 'File #'],
        rows: [{ cells: ['NRF', '1001'] }],
        totalRows: 1,
        problems: [],
        warnings: ['2 lines for 1099 contractors are not in this file.'],
      }
    : {
        layout,
        fileName: 'payroll.csv',
        columns: ['batch_id'],
        rows: [{ cells: ['b1'] }],
        totalRows: 45,
        problems: ['No ADP file number for: Nurse, Casey.'],
        warnings: [],
      }

function mount(isDraft = true) {
  const calls: string[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      const u = new URL(url, 'http://x')
      calls.push(`${init?.method ?? 'GET'} ${u.pathname}${u.search}`)
      const json = (v: unknown) => Promise.resolve(new Response(JSON.stringify(v)))
      if (u.pathname.endsWith('/layout')) return json(LAYOUTS)
      if (u.pathname.endsWith('/preview')) return json(preview(u.searchParams.get('layout') ?? ''))
      if (u.pathname.endsWith('/csv')) return Promise.resolve(new Response('a,b'))
      return json({ payrollBatchId: 'b1', status: 'Exported' })
    }),
  )
  const onClose = vi.fn()
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <PayrollExportDialog batchId="b1" isDraft={isDraft} open onClose={onClose} />
    </QueryClientProvider>,
  )
  return { calls, onClose }
}

describe('PayrollExportDialog', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
    saved.names.length = 0
  })

  it('shows what stops a layout, and does not let the batch be exported until it is fixed', async () => {
    mount()
    expect(await screen.findByText('No ADP file number for: Nurse, Casey.')).toBeInTheDocument()
    expect(screen.getByText(/45 rows/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Export and download' })).toBeDisabled()
  })

  it('checks the chosen layout, then exports in it and downloads the file', async () => {
    const { calls, onClose } = mount()
    const user = userEvent.setup()
    await screen.findByText('No ADP file number for: Nurse, Casey.')

    await user.selectOptions(screen.getByLabelText('Layout'), 'AdpWorkforceNow')
    expect(await screen.findByText(/2 lines for 1099 contractors/)).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Export and download' }))

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(calls).toContain('POST /api/v1/payroll-batch/b1/export?layout=AdpWorkforceNow')
    expect(calls).toContain('GET /api/v1/payroll-batch/b1/csv?layout=AdpWorkforceNow')
    expect(saved.names).toEqual(['PRNRFEPI.csv'])
  })

  it('only downloads an exported batch, without locking it again', async () => {
    const { calls, onClose } = mount(false)
    const user = userEvent.setup()
    await screen.findByText('No ADP file number for: Nurse, Casey.')
    await user.selectOptions(screen.getByLabelText('Layout'), 'AdpWorkforceNow')
    await screen.findByText(/2 lines for 1099 contractors/)

    await user.click(screen.getByRole('button', { name: 'Download' }))

    await waitFor(() => expect(onClose).toHaveBeenCalled())
    expect(calls.some((c) => c.startsWith('POST'))).toBe(false)
  })
})
