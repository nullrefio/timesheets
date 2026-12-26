import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from '../components/Toast'
import ApprovalSettings from './ApprovalSettings'

const FACILITY = {
  facilityId: 'f1',
  name: 'Lakeside',
  timeZoneId: 'America/Chicago',
  weekStartDay: 'Monday',
  addressLine1: null,
  city: null,
  state: 'IL',
  postalCode: null,
  latitude: null,
  longitude: null,
  geofenceMeters: 300,
  billingContactName: null,
  billingContactEmail: null,
  paymentTermsDays: 30,
  defaultBreakMinutes: 30,
  approverAttestation: false,
  credentialGate: 'Block',
  smsReplyApproval: false,
  externalSource: null,
  externalReference: null,
  isActive: true,
}

function mount() {
  const sent: { url: string; method: string; body: unknown }[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      const method = init?.method ?? 'GET'
      const json = (v: unknown) => Promise.resolve(new Response(JSON.stringify(v)))
      if (method !== 'GET') {
        sent.push({ url, method, body: JSON.parse(String(init?.body)) })
        return json(FACILITY)
      }
      if (url.endsWith('/facility/f1/approver'))
        return json([
          {
            appUserId: 'u1',
            displayName: 'Pat Primary',
            email: 'pat@x.test',
            isActive: true,
            isBackup: false,
          },
          {
            appUserId: 'u2',
            displayName: 'Bo Backup',
            email: 'bo@x.test',
            isActive: true,
            isBackup: true,
          },
        ])
      if (url.endsWith('/facility')) return json([FACILITY])
      return json([])
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <ToastProvider>
        <ApprovalSettings />
      </ToastProvider>
    </QueryClientProvider>,
  )
  return sent
}

describe('ApprovalSettings', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('switches text approval on without touching the other facility settings', async () => {
    const sent = mount()
    const user = userEvent.setup()
    await screen.findByRole('option', { name: 'Lakeside' })
    await user.selectOptions(screen.getByLabelText('Facility'), 'f1')

    await user.click(await screen.findByLabelText(/Approvers may approve by replying YES/))

    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0]).toMatchObject({ method: 'PUT', url: expect.stringContaining('/facility/f1') })
    expect(sent[0].body).toMatchObject({
      name: 'Lakeside',
      paymentTermsDays: 30,
      smsReplyApproval: true,
    })
    expect(sent[0].body).not.toHaveProperty('credentialGate')
  })

  it('marks an approver as a backup', async () => {
    const sent = mount()
    const user = userEvent.setup()
    await screen.findByRole('option', { name: 'Lakeside' })
    await user.selectOptions(screen.getByLabelText('Facility'), 'f1')
    expect(await screen.findByLabelText('Bo Backup is a backup')).toBeChecked()

    await user.click(screen.getByLabelText('Pat Primary is a backup'))

    await waitFor(() => expect(sent).toHaveLength(1))
    expect(sent[0]).toMatchObject({
      method: 'POST',
      url: expect.stringContaining('/facility/f1/approver'),
      body: { appUserId: 'u1', isBackup: true },
    })
  })
})
