import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { ShiftEntry, ShiftTemplate, Timesheet, TimesheetDocument } from '../lib/api'
import { ToastProvider } from './Toast'
import { WeekGrid } from './WeekGrid'

const entry = (
  id: string,
  start: string,
  end: string,
  over: Partial<ShiftEntry> = {},
): ShiftEntry =>
  ({
    shiftEntryId: id,
    timesheetId: 't-1',
    start,
    end,
    unpaidBreakMinutes: 30,
    paidMinutes: 690,
    shiftType: 'Regular',
    isVoid: false,
    correctionStatus: 'NotApplicable',
    ...over,
  }) as ShiftEntry

function sheet(entries: ShiftEntry[] = [], over: Partial<Timesheet> = {}): Timesheet {
  return {
    timesheetId: 't-1',
    assignmentId: 'a-1',
    weekStart: '2026-10-05',
    weekEnd: '2026-10-11',
    timeZoneId: 'America/Chicago',
    status: 'Draft',
    isEditable: true,
    totalPaidMinutes: 0,
    defaultBreakMinutes: 30,
    lastShift: null,
    entries,
    ...over,
  } as Timesheet
}

const DAYS: ShiftTemplate = {
  shiftTemplateId: 'p-1',
  assignmentId: 'a-1',
  name: 'Days 7a-7p',
  startMinute: 420,
  durationMinutes: 720,
  unpaidBreakMinutes: 30,
  shiftType: 'Regular',
} as ShiftTemplate

interface Call {
  method: string
  url: string
  body: unknown
}

function mount(
  timesheet: Timesheet,
  opts: {
    templates?: ShiftTemplate[]
    onBulk?: (body: { add: unknown[]; update: unknown[]; deleteIds: string[] }) => Response
    onCopy?: () => Response
    onDirty?: (dirty: boolean) => void
    scans?: TimesheetDocument[]
  } = {},
) {
  const calls: Call[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn((url: string, init?: RequestInit) => {
      const method = init?.method ?? 'GET'
      const body = init?.body ? JSON.parse(init.body as string) : undefined
      calls.push({ method, url, body })
      if (url.includes('/shift-template'))
        return Promise.resolve(new Response(JSON.stringify(opts.templates ?? [])))
      if (url.endsWith('/entries/bulk')) {
        const custom = opts.onBulk?.(body)
        if (custom) return Promise.resolve(custom)
        const added = (
          body.add as { start: string; end: string; unpaidBreakMinutes: number }[]
        ).map((b, i) => entry(`new-${i}`, b.start, b.end))
        const updated = (
          body.update as { shiftEntryId: string; entry: { start: string; end: string } }[]
        ).map((u) => entry(u.shiftEntryId, u.entry.start, u.entry.end))
        return Promise.resolve(
          new Response(JSON.stringify({ added, updated, deletedIds: body.deleteIds })),
        )
      }
      if (url.endsWith('/copy-previous'))
        return Promise.resolve(opts.onCopy?.() ?? new Response('{}'))
      return Promise.resolve(new Response('{}'))
    }),
  )
  render(
    <QueryClientProvider
      client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}
    >
      <MemoryRouter>
        <ToastProvider>
          <WeekGrid sheet={timesheet} onDirtyChange={opts.onDirty} scans={opts.scans} />
        </ToastProvider>
      </MemoryRouter>
    </QueryClientProvider>,
  )
  return calls
}

const bulkCalls = (calls: Call[]) => calls.filter((c) => c.url.endsWith('/entries/bulk'))

describe('WeekGrid', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('has a row for every day, shows saved shifts and totals them', () => {
    mount(
      sheet([
        entry('a', '2026-10-05T07:00:00', '2026-10-05T19:00:00'),
        entry('b', '2026-10-08T19:00:00', '2026-10-09T07:00:00'),
      ]),
    )

    expect(screen.getByLabelText('Mon Oct 5 start')).toHaveValue('7a')
    expect(screen.getByLabelText('Mon Oct 5 end')).toHaveValue('7p')
    expect(screen.getByLabelText('Thu Oct 8 end')).toHaveValue('7a')
    expect(screen.getByText('+1 day')).toBeInTheDocument()
    expect(screen.getByLabelText('Tue Oct 6 start')).toHaveValue('')
    expect(screen.getByLabelText('Sun Oct 11 start')).toBeInTheDocument()
    const total = screen.getByRole('row', { name: /Week total/ })
    expect(within(total).getByText('23.00')).toBeInTheDocument()
  })

  it('saves one row on Enter with the overnight end on the next day, and nothing for blank rows', async () => {
    const user = userEvent.setup()
    const calls = mount(sheet())

    await user.type(screen.getByLabelText('Tue Oct 6 start'), '7p')
    await user.type(screen.getByLabelText('Tue Oct 6 end'), '7a{Enter}')

    await waitFor(() => expect(bulkCalls(calls)).toHaveLength(1))
    expect(bulkCalls(calls)[0].body).toEqual({
      add: [
        {
          start: '2026-10-06T19:00:00',
          end: '2026-10-07T07:00:00',
          unpaidBreakMinutes: 30,
          shiftType: 'Regular',
          unit: null,
          note: null,
        },
      ],
      update: [],
      deleteIds: [],
    })
    expect(await screen.findByText('Saved 1 change.')).toBeInTheDocument()
  })

  it('saves the whole week in one request: adds, changes and deletes', async () => {
    const user = userEvent.setup()
    const calls = mount(
      sheet([
        entry('a', '2026-10-05T07:00:00', '2026-10-05T19:00:00'),
        entry('b', '2026-10-06T07:00:00', '2026-10-06T19:00:00'),
      ]),
    )

    await user.clear(screen.getByLabelText('Mon Oct 5 end'))
    await user.type(screen.getByLabelText('Mon Oct 5 end'), '8p')
    await user.click(screen.getByRole('button', { name: 'Tue Oct 6 clear' }))
    await user.type(screen.getByLabelText('Wed Oct 7 start'), '7a')
    await user.type(screen.getByLabelText('Wed Oct 7 end'), '3p')
    await user.click(screen.getByRole('button', { name: 'Save week' }))

    await waitFor(() => expect(bulkCalls(calls)).toHaveLength(1))
    const body = bulkCalls(calls)[0].body as {
      add: { start: string }[]
      update: { shiftEntryId: string; entry: { end: string } }[]
      deleteIds: string[]
    }
    expect(body.add.map((a) => a.start)).toEqual(['2026-10-07T07:00:00'])
    expect(body.update.map((u) => [u.shiftEntryId, u.entry.end])).toEqual([
      ['a', '2026-10-05T20:00:00'],
    ])
    expect(body.deleteIds).toEqual(['b'])
    expect(await screen.findByText('Saved 3 changes.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save week' })).toBeDisabled()
  })

  it('refuses a half-filled row before asking the server', async () => {
    const user = userEvent.setup()
    const calls = mount(sheet())

    await user.type(screen.getByLabelText('Mon Oct 5 start'), '7a')
    // leaving the start fills in the end from nothing: no earlier shift, so it stays blank
    await user.click(screen.getByRole('button', { name: 'Save week' }))

    expect(await screen.findByText('Enter an end time.')).toBeInTheDocument()
    expect(bulkCalls(calls)).toHaveLength(0)
  })

  it('puts a server refusal on the row that caused it, and keeps what was typed', async () => {
    const user = userEvent.setup()
    mount(sheet(), {
      onBulk: () =>
        new Response(
          JSON.stringify({
            title: 'The request was rejected',
            detail: 'x',
            errors: { 'Add[1].Start': ['The shift overlaps another recorded shift.'] },
          }),
          { status: 422 },
        ),
    })

    await user.type(screen.getByLabelText('Mon Oct 5 start'), '7a')
    await user.type(screen.getByLabelText('Mon Oct 5 end'), '7p')
    await user.type(screen.getByLabelText('Tue Oct 6 start'), '7a')
    await user.type(screen.getByLabelText('Tue Oct 6 end'), '7p')
    await user.click(screen.getByRole('button', { name: 'Save week' }))

    const alert = await screen.findByText('The shift overlaps another recorded shift.')
    expect(alert.closest('tr')?.previousElementSibling).toContainElement(
      screen.getByLabelText('Tue Oct 6 start'),
    )
    expect(screen.getByLabelText('Tue Oct 6 end')).toHaveValue('7p')
    expect(screen.getByRole('button', { name: 'Save week' })).toBeEnabled()
  })

  it('applies a pattern to the ticked days', async () => {
    const user = userEvent.setup()
    mount(sheet(), { templates: [DAYS] })

    await user.click(await screen.findByRole('button', { name: 'Days 7a-7p' }))
    const days = screen.getByRole('group', { name: 'Days for Days 7a-7p' })
    await user.click(within(days).getByLabelText('Mon'))
    await user.click(within(days).getByLabelText('Wed'))
    await user.click(within(days).getByRole('button', { name: 'Apply to days' }))

    expect(screen.getByLabelText('Mon Oct 5 start')).toHaveValue('7a')
    expect(screen.getByLabelText('Mon Oct 5 end')).toHaveValue('7p')
    expect(screen.getByLabelText('Wed Oct 7 start')).toHaveValue('7a')
    expect(screen.getByLabelText('Tue Oct 6 start')).toHaveValue('')
  })

  it('fills a new row from the last shift, and the end from a typed start', async () => {
    const user = userEvent.setup()
    mount(
      sheet([], {
        lastShift: {
          startMinute: 420,
          durationMinutes: 600,
          unpaidBreakMinutes: 60,
          shiftType: 'Regular',
          unit: 'ICU',
        } as Timesheet['lastShift'],
      }),
    )

    await user.click(screen.getByRole('button', { name: 'Mon Oct 5 use the usual shift' }))
    expect(screen.getByLabelText('Mon Oct 5 start')).toHaveValue('7a')
    expect(screen.getByLabelText('Mon Oct 5 end')).toHaveValue('5p')
    expect(screen.getByLabelText('Mon Oct 5 unpaid break in minutes')).toHaveValue(60)
    expect(screen.getByLabelText('Mon Oct 5 unit')).toHaveValue('ICU')

    await user.type(screen.getByLabelText('Tue Oct 6 start'), '8a')
    await user.tab()
    expect(screen.getByLabelText('Tue Oct 6 end')).toHaveValue('6p')
  })

  it('copies last week, shows what was left out, and fills the rows', async () => {
    const user = userEvent.setup()
    const calls = mount(sheet(), {
      onCopy: () =>
        new Response(
          JSON.stringify({
            copied: [entry('c1', '2026-10-05T07:00:00', '2026-10-05T19:00:00')],
            skipped: [
              {
                start: '2026-10-06T07:00:00',
                reason: 'The shift overlaps another recorded shift.',
              },
            ],
            nothingToCopy: false,
          }),
        ),
    })

    await user.click(screen.getByRole('button', { name: 'Copy last week' }))

    expect(await screen.findByText('Copied 1 shift. 1 could not be copied.')).toBeInTheDocument()
    expect(screen.getByLabelText('Mon Oct 5 start')).toHaveValue('7a')
    expect(
      screen.getByText(/Tue Oct 6, 7a: The shift overlaps another recorded shift\./),
    ).toBeInTheDocument()
    expect(calls.some((c) => c.method === 'POST' && c.url.endsWith('/t-1/copy-previous'))).toBe(
      true,
    )
  })

  it('says so when last week has nothing to copy', async () => {
    const user = userEvent.setup()
    mount(sheet(), {
      onCopy: () => new Response(JSON.stringify({ copied: [], skipped: [], nothingToCopy: true })),
    })

    await user.click(screen.getByRole('button', { name: 'Copy last week' }))

    expect(await screen.findByText('Last week has no shifts to copy.')).toBeInTheDocument()
  })

  it('reports unsaved changes, and discarding puts the saved week back', async () => {
    const user = userEvent.setup()
    const onDirty = vi.fn()
    mount(sheet([entry('a', '2026-10-05T07:00:00', '2026-10-05T19:00:00')]), { onDirty })

    await user.clear(screen.getByLabelText('Mon Oct 5 start'))
    await waitFor(() => expect(onDirty).toHaveBeenLastCalledWith(true))
    expect(screen.getByText('Unsaved changes')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Copy last week' })).toBeDisabled()

    await user.click(screen.getByRole('button', { name: 'Discard changes' }))

    expect(screen.getByLabelText('Mon Oct 5 start')).toHaveValue('7a')
    await waitFor(() => expect(onDirty).toHaveBeenLastCalledWith(false))
  })

  it('counts the night the clocks change as 13 hours', () => {
    mount(
      sheet([entry('n', '2026-10-31T19:00:00', '2026-11-01T07:00:00', { unpaidBreakMinutes: 0 })], {
        weekStart: '2026-10-26',
        weekEnd: '2026-11-01',
      }),
    )

    const total = screen.getByRole('row', { name: /Week total/ })
    expect(within(total).getByText('13.00')).toBeInTheDocument()
  })
})

const scan = {
  documentId: 'd1',
  fileName: 'week.pdf',
  contentType: 'application/pdf',
  sizeBytes: 1000,
  extractionStatus: 'Succeeded',
  extractionMessage: 'Suggested hours are shown for you to check.',
  suggestion: {
    signerName: 'Pat Lee',
    notes: null,
    shifts: [
      {
        date: '2026-10-06',
        start: '07:00',
        end: '19:30',
        breakMinutes: 30,
        unit: 'ICU',
        confidence: 0.6,
        uncertainFields: ['end'],
      },
    ],
  },
} as TimesheetDocument

describe('WeekGrid with a scan', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('fills suggested rows for review and saves nothing until Save week', async () => {
    const user = userEvent.setup()
    const calls = mount(sheet(), { scans: [scan] })

    await user.click(screen.getByRole('button', { name: 'Fill the week from this scan' }))

    expect(screen.getByLabelText('Tue Oct 6 start')).toHaveValue('7a')
    expect(screen.getByLabelText('Tue Oct 6 end')).toHaveValue('7:30p')
    expect(screen.getByText('From scan, not saved')).toBeInTheDocument()
    expect(screen.getByText(/Check: end, start, break/)).toBeInTheDocument()
    expect(screen.getByLabelText('Tue Oct 6 end')).toHaveAttribute('data-unsure')
    expect(screen.getByRole('status')).toHaveTextContent('Check the highlighted rows')
    expect(bulkCalls(calls)).toHaveLength(0)

    await user.click(screen.getByRole('button', { name: 'Save week' }))

    await waitFor(() => expect(bulkCalls(calls)).toHaveLength(1))
    expect((bulkCalls(calls)[0].body as { add: unknown[] }).add).toHaveLength(1)
    await waitFor(() => expect(screen.queryByText('From scan, not saved')).not.toBeInTheDocument())
  })

  it('does not overwrite a day that already has hours', async () => {
    const user = userEvent.setup()
    mount(sheet([entry('a', '2026-10-06T08:00:00', '2026-10-06T16:00:00')]), { scans: [scan] })

    await user.click(screen.getByRole('button', { name: 'Fill the week from this scan' }))

    expect(screen.getByLabelText('Tue Oct 6 start')).toHaveValue('8a')
    expect(screen.getByRole('status')).toHaveTextContent('already have hours')
  })

  it('offers nothing for a scan the reader could not use', () => {
    mount(sheet(), {
      scans: [{ ...scan, extractionStatus: 'Failed', suggestion: null } as TimesheetDocument],
    })

    expect(
      screen.queryByRole('button', { name: 'Fill the week from this scan' }),
    ).not.toBeInTheDocument()
  })
})
