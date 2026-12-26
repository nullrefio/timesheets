import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { FacilityPortal as PortalData } from '../lib/api'
import FacilityPortal from './FacilityPortal'

const DATA: PortalData = {
  facilities: [{ facilityId: 'f1', name: 'Lakeside' }],
  facilityId: null,
  totalSpend: 2600,
  openInvoiceCount: 1,
  openBalance: 2600,
  awaitingApproval: 2,
  oldestWaitingDays: 3,
}

const OPEN = {
  invoiceId: 'i1',
  invoiceNumber: 'INV-1',
  facilityName: 'Lakeside',
  status: 'Issued',
  periodStart: '2026-10-05',
  periodEnd: '2026-10-11',
  dueDate: '2026-10-01',
  total: 2600,
  balance: 2600,
  isOverdue: true,
}

const CLINICIAN = {
  clinicianName: 'Ana Reyes',
  facilityName: 'Lakeside',
  title: 'RN',
  assignmentEnd: '2026-12-01',
  credentialStatus: 'Expiring',
  credentialDetail: 'BLS expires Oct 30, 2026',
}

function page(items: unknown[], totalItems = items.length) {
  return {
    items,
    totalItems,
    pageNumber: 1,
    pageSize: 10,
    totalPages: Math.max(1, Math.ceil(totalItems / 10)),
  }
}

type Pages = Partial<
  Record<'weeks' | 'units' | 'open-invoices' | 'paid-invoices' | 'clinicians', unknown>
>

function mount(data: PortalData, pages: Pages = {}) {
  const defaults: Pages = {
    weeks: page([{ weekStart: '2026-10-05', amount: 2600 }]),
    units: page([{ unit: 'ICU', minutes: 2400, amount: 2600 }]),
    'open-invoices': page([OPEN]),
    'paid-invoices': page([]),
    clinicians: page([CLINICIAN]),
  }
  const all = { ...defaults, ...pages }
  vi.stubGlobal(
    'fetch',
    vi.fn((input: RequestInfo | URL) => {
      const url = String(input instanceof Request ? input.url : input)
      const key = Object.keys(all).find((k) => url.includes(`/facility-portal/${k}`))
      return Promise.resolve(new Response(JSON.stringify(key ? all[key as keyof Pages] : data)))
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <MemoryRouter>
        <FacilityPortal />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

describe('FacilityPortal', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('shows spend, the open balance and what is waiting for approval', async () => {
    mount(DATA)
    const summary = await screen.findByLabelText('Facility summary')
    expect(summary).toHaveTextContent('$2,600.00')
    expect(summary).toHaveTextContent('1 open invoice')
    expect(summary).toHaveTextContent('Oldest has waited 3 days')
    expect(screen.getByRole('link', { name: 'Review' })).toHaveAttribute('href', '/approvals')
    expect(await screen.findByText('ICU')).toBeInTheDocument()
  })

  it('links an open invoice to its page for payment and flags it as overdue', async () => {
    mount(DATA)
    expect(await screen.findByRole('link', { name: 'Pay' })).toHaveAttribute('href', '/invoices/i1')
    expect(screen.getByText(/Overdue/)).toBeInTheDocument()
  })

  it('shows each clinician credential standing without documents', async () => {
    mount(DATA)
    expect(await screen.findByText('Expiring soon')).toBeInTheDocument()
    expect(screen.getByText(/BLS expires Oct 30, 2026/)).toBeInTheDocument()
  })

  it('offers a facility selector only when there is more than one facility', async () => {
    mount({
      ...DATA,
      facilities: [...DATA.facilities, { facilityId: 'f2', name: 'Elsewhere' }],
    })
    expect(await screen.findByLabelText('Facility')).toBeInTheDocument()
  })

  it('pages a grid that has more rows than fit on one page', async () => {
    const rows = Array.from({ length: 10 }, (_, i) => ({
      ...CLINICIAN,
      clinicianName: `Nurse ${i}`,
    }))
    mount(DATA, { clinicians: page(rows, 60) })
    expect(await screen.findByText('Nurse 0')).toBeInTheDocument()
    expect(screen.getAllByRole('navigation').length).toBeGreaterThan(0)
  })
})
