import type { Page, Route } from '@playwright/test'

/** A small in-test stand-in for the API: enough state to walk the main flows through the real UI. */

export function isoDate(d: Date): string {
  const p = (n: number) => String(n).padStart(2, '0')
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}`
}

export function weekOf(today = new Date()): { weekStart: string; weekEnd: string } {
  const start = new Date(today.getFullYear(), today.getMonth(), today.getDate())
  start.setDate(start.getDate() - ((start.getDay() + 6) % 7)) // Monday
  const end = new Date(start)
  end.setDate(end.getDate() + 6)
  return { weekStart: isoDate(start), weekEnd: isoDate(end) }
}

function addDays(iso: string, days: number): string {
  const [y, m, d] = iso.split('-').map(Number)
  return isoDate(new Date(y, m - 1, d + days))
}

type Entry = Record<string, unknown>

interface State {
  status: 'Draft' | 'Submitted' | 'Approved' | 'Invoiced'
  opened: boolean
  entries: Entry[]
  invoice: null | { status: 'Draft' | 'Issued'; number: string | null }
  linkUsed: boolean
  /** Board cards whose status the fake has changed, by timesheet id. */
  boardStatus: Record<string, string>
  /** Board actions the fake received, as `<id> <action>`, in order. */
  boardCalls: string[]
  /** Invoices (other than the flow's own inv-1) whose status the fake has changed. */
  invoiceStatus: Record<string, string>
  /** Invoice and payroll actions the fake received, as `<id> <action>`, in order. */
  moneyCalls: string[]
  /** True once the fake's one inbox message has been opened. */
  inboxRead?: boolean
  /** Query strings of the report/summary requests, in order. */
  summaryRequests?: string[]
  /** The fake time clock: whether the clinician is clocked in or on a break, and the punches received in order. */
  clock: { clockedIn: boolean; onBreak: boolean; punches: string[] }
  /** Scans uploaded to the week, as the API returns them (with the reader's suggestions). */
  scans: Record<string, unknown>[]
}

export const inboxMessage = () => ({
  messageId: 'm-1',
  kind: 'TimesheetApproved',
  channel: 'Email',
  recipientName: 'Test User',
  recipientAddress: 'someone@example.test',
  subject: 'Your timesheet was approved',
  preview: 'Your week is approved.',
  createdUtc: '2026-10-05T08:00:00',
  readUtc: null,
  deliveryStatus: 'Stored',
  providerStatus: null,
  relatedEntityType: 'Timesheet',
  relatedEntityId: SHEET_ID,
  recipientUserId: 'u-1',
})

/** A 1x1 transparent PNG, standing in for an uploaded scan. */
const PIXEL =
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg=='

export const TOKEN = 'good-token'
export const SHEET_ID = 'ts-1'

const paid = (start: string, end: string, brk: number) =>
  Math.round((Date.parse(`${end}Z`) - Date.parse(`${start}Z`)) / 60000) - brk

/** A paged response shaped like the API's `PaginatedResponseModel`, cut from `items` by the request's PageNumber and PageSize. */
function paged<T>(items: T[], url: URL, sortableFields: string[] = []) {
  const size = Number(url.searchParams.get('PageSize') ?? 25)
  const number = Number(url.searchParams.get('PageNumber') ?? 1)
  return {
    items: items.slice((number - 1) * size, number * size),
    search: url.searchParams.get('Search'),
    order: url.searchParams.get('Order'),
    totalItems: items.length,
    pageNumber: number,
    pageSize: size,
    totalPages: Math.ceil(items.length / size),
    sortableFields,
    noCount: false,
    noCountLookAhead: 0,
    isLastPage: number * size >= items.length,
  }
}

export async function installFakeApi(
  page: Page,
  role: 'Clinician' | 'Approver' | 'Billing' | 'Admin',
  options: { extraApproved?: number } = {},
) {
  const { weekStart, weekEnd } = weekOf()
  const today = isoDate(new Date())
  const state: State = {
    status: 'Draft',
    opened: false,
    entries: [],
    invoice: null,
    linkUsed: false,
    boardStatus: {},
    boardCalls: [],
    invoiceStatus: {},
    moneyCalls: [],
    auditCalls: [] as string[],
    clock: { clockedIn: false, onBreak: false, punches: [] },
    scans: [],
  }

  const users = {
    Admin: {
      permissions: [
        'TimesheetView',
        'TimesheetRecord',
        'TimesheetApprove',
        'InvoiceView',
        'InvoiceManage',
        'PayrollView',
        'AssignmentView',
        'FacilityView',
        'AuditView',
      ],
      displayName: 'Alex Admin',
    },
    Clinician: {
      permissions: ['TimesheetRecord', 'TimesheetView', 'AssignmentView'],
      displayName: 'Casey Clinician',
    },
    Approver: { permissions: ['TimesheetApprove', 'TimesheetView'], displayName: 'Avery Approver' },
    Billing: {
      permissions: ['InvoiceView', 'InvoiceManage', 'TimesheetView', 'FacilityView'],
      displayName: 'Bailey Billing',
    },
  }

  const clockStatus = () => ({
    isClockedIn: state.clock.clockedIn,
    assignmentId: state.clock.clockedIn ? 'as-1' : null,
    facilityName: state.clock.clockedIn ? 'Lakeside' : null,
    clockedInUtc: state.clock.clockedIn ? '2026-10-06T12:00:00' : null,
    clockedInLocal: state.clock.clockedIn ? '2026-10-06T07:00:00' : null,
    onBreak: state.clock.onBreak,
    breakStartedUtc: state.clock.onBreak ? '2026-10-06T16:00:00' : null,
    breakMinutes: 0,
    locationStatus: state.clock.clockedIn ? 'NotShared' : null,
    choices: [{ assignmentId: 'as-1', facilityName: 'Lakeside', title: 'Locum RN' }],
    lastPunch: null,
    shiftEntry: null,
  })

  const sheet = () => ({
    timesheetId: SHEET_ID,
    assignmentId: 'as-1',
    clinicianName: 'Casey Clinician',
    facilityName: 'Lakeside Medical',
    weekStart,
    weekEnd,
    status: state.status,
    totalPaidMinutes: state.entries.reduce((n, e) => n + (e.paidMinutes as number), 0),
    expenseTotal: 0,
    pendingCorrectionCount: 0,
    workerType: 'W2',
    assignmentTitle: 'Locum RN',
    overtimeMinutes: 0,
    submissionCount: state.status === 'Draft' ? 0 : 1,
    approverAttestationRequired: false,
    billAmount: null,
    timeZoneId: 'America/Chicago',
    isEditable: state.status === 'Draft',
    defaultBreakMinutes: 30,
    lastShift: null,
    entries: state.entries,
  })

  const invoice = () => ({
    invoiceId: 'inv-1',
    facilityId: 'f-1',
    facilityName: 'Lakeside Medical',
    status: state.invoice?.status ?? 'Draft',
    invoiceNumber: state.invoice?.number ?? null,
    periodStart: weekStart,
    periodEnd: weekEnd,
    total: 650,
    lines: [
      {
        invoiceLineId: 'l-1',
        sortOrder: 1,
        kind: 'Time',
        description: 'Casey Clinician: Regular',
        rateType: 'Regular',
        minutes: 600,
        units: 0,
        billRate: 65,
        amount: 650,
      },
    ],
  })

  const marginRow = (id: string, name: string, weeks: number) => ({
    id,
    name,
    billedAmount: 14300,
    payAmount: 10100,
    marginAmount: 4200,
    marginPercent: 29.4,
    weeklyMargin: Array.from({ length: weeks }, (_, i) => 300 + i * 20),
  })

  const summary = (weeks: number) => ({
    periodStart: addDays(weekStart, -7 * (weeks - 1)),
    periodEnd: weekEnd,
    weeks: Array.from({ length: weeks }, (_, i) => ({
      weekStart: addDays(weekStart, -7 * (weeks - 1 - i)),
      regularMinutes: 2400 + i * 60,
      overtimeMinutes: i % 3 === 0 ? 180 : 0,
      doubleTimeMinutes: 0,
      onCallCallBackMinutes: 120,
      billedAmount: 3000 + i * 100,
      payAmount: 2200 + i * 70,
      timesheetCount: 5,
    })),
    statusTotals: [
      { status: 'Draft', count: 3, billedAmount: 0 },
      { status: 'Submitted', count: 4, billedAmount: 0 },
      { status: 'Rejected', count: 1, billedAmount: 0 },
      { status: 'Approved', count: 6, billedAmount: 5200 },
      { status: 'Invoiced', count: 9, billedAmount: 9100 },
    ],
    facilities: [
      {
        facilityId: 'f-1',
        name: 'Lakeside Medical',
        city: 'Chicago',
        state: 'IL',
        paymentTermsDays: 30,
        activeClinicians: 4,
        minutes: 9600,
        billedAmount: 14300,
        payAmount: 10100,
        submittedCount: 2,
        receivableAmount: 5200,
        weeklyBilled: Array.from({ length: weeks }, (_, i) => 900 + i * 40),
        dsoDays: 41.5,
      },
    ],
    margin: {
      byFacility: [marginRow('f-1', 'Lakeside Medical', weeks)],
      byClinician: [marginRow('c-1', 'Casey Clinician', weeks)],
      byAccountManager: [marginRow('u-1', 'Avery Accounts', weeks)],
    },
    cashForecast: {
      approvalRate: 0.9,
      buckets: [
        [-89, -60, 2000, 0, 0, 0],
        [-59, -30, 2500, 0, 0, 0],
        [-29, 0, 3000, 0, 0, 0],
        [1, 30, 0, 4200, 0, 0],
        [31, 60, 0, 500, 5200, 3600],
        [61, 90, 0, 0, 0, 0],
      ].map(
        ([startDay, endDay, collected, openInvoices, approvedNotInvoiced, submittedWeighted]) => ({
          startDay,
          endDay,
          collected,
          openInvoices,
          approvedNotInvoiced,
          submittedWeighted,
        }),
      ),
    },
    dso: { days: 41.5, previousDays: 38 },
    revenueAtRisk: {
      waitingOnApproversAmount: 4800,
      waitingOnApproversCount: 2,
      stages: [
        { stage: 'DraftPastWeekEnd', count: 3, amount: 2400 },
        { stage: 'SubmittedOverTwoDays', count: 2, amount: 4800 },
        { stage: 'Rejected', count: 1, amount: 800 },
        { stage: 'ApprovedNotInvoiced', count: 6, amount: 5200 },
        { stage: 'Overdue', count: 1, amount: 500 },
      ],
    },
    cycleTime: {
      steps: [
        { step: 'ShiftEndToSubmitted', samples: 12, medianDays: 1.5, p90Days: 3 },
        { step: 'SubmittedToApproved', samples: 12, medianDays: 2, p90Days: 5.5 },
        { step: 'ApprovedToInvoiced', samples: 9, medianDays: 4, p90Days: 7 },
        { step: 'InvoicedToPaid', samples: 4, medianDays: 33, p90Days: 41 },
      ],
      weekly: Array.from({ length: weeks }, (_, i) => ({
        weekStart: addDays(weekStart, -7 * (weeks - 1 - i)),
        medianDays: 3 + (i % 3),
      })),
    },
    overtimeExposure: {
      byFacility: [
        {
          id: 'f-1',
          name: 'Lakeside Medical',
          totalMinutes: 9600,
          overtimeMinutes: 540,
          doubleTimeMinutes: 0,
          leaks: ['BillMultiplierBelowPay'],
        },
      ],
      byClinician: [
        {
          id: 'c-1',
          name: 'Casey Clinician',
          totalMinutes: 2400,
          overtimeMinutes: 300,
          doubleTimeMinutes: 0,
          leaks: [],
        },
      ],
    },
    runway: [
      {
        assignmentId: 'as-1',
        clinicianName: 'Casey Clinician',
        facilityName: 'Lakeside Medical',
        endDate: addDays(weekEnd, 20),
        daysLeft: 21,
        weeklyBilled: 2600,
        revenueAtStake: 7800,
        externalSource: 'Hirehub',
        externalReference: 'HH-1',
      },
    ],
    credentialsExpiring: {
      count: 1,
      expiredCount: 0,
      items: [
        {
          clinicianId: 'c-1',
          clinicianName: 'Casey Clinician',
          credentialType: 'RN license',
          expiresDate: addDays(weekEnd, 12),
          daysLeft: 12,
        },
      ],
    },
    flags: [{ kind: 'LongShift', count: 2, severity: 'Alert' }],
    receivables: {
      dueIn7: { amount: 1000, count: 1 },
      dueIn8To30: { amount: 4200, count: 2 },
      dueIn31To60: { amount: 0, count: 0 },
      overdue: { amount: 500, count: 1 },
      collectedAmount: 8000,
    },
    payByWorkerType: { w2Amount: 8000, contractor1099Amount: 2100 },
    attention: [
      { kind: 'RejectedTimesheets', count: 1 },
      {
        kind: 'DraftInvoice',
        count: 1,
        invoiceId: 'inv-1',
        facilityId: 'f-1',
        facilityName: 'Lakeside Medical',
        amount: 650,
      },
    ],
  })

  const json = (route: Route, body: unknown, status = 200) =>
    route.fulfill({ status, contentType: 'application/json', body: JSON.stringify(body) })

  await page.route('**/api/v1/**', async (route) => {
    const req = route.request()
    const url = new URL(req.url())
    const path = url.pathname.replace('/api/v1', '')
    const method = req.method()

    if (path === '/auth/login') {
      const body = req.postDataJSON() as { password: string }
      if (body.password !== 'right' && body.password !== 'Demo-pass-2026')
        return json(route, { detail: 'Email or password is wrong.' }, 401)
      return json(route, {
        accessToken: 'tok',
        expiresAtUtc: '2030-01-01T00:00:00Z',
        role,
        userId: 'u-1',
        displayName: users[role].displayName,
      })
    }
    if (path === '/message-sample') {
      return json(route, [
        {
          kind: 'TimesheetReady',
          subject: 'Your week is ready to submit',
          preheader: '36.0 hours at Mercy General.',
          paragraphs: ['You have 36.0 hours at Mercy General and nothing submitted.'],
          buttonLabel: 'Open my week',
          sms: 'Your week at Mercy General is ready to submit: https://ts.example/w/AB12',
        },
        {
          kind: 'ApprovalRequested',
          subject: 'Timesheet ready: Jordan Lee, Oct 19-25 · 36.0 h',
          preheader: 'Review and approve it.',
          paragraphs: ['Jordan Lee submitted time for the week of Oct 19-25: 36.0 hours.'],
          buttonLabel: 'Review and approve',
          sms: "Jordan Lee's timesheet for Oct 19-25 is ready: 36.0 h. Approve: https://ts.example/a/7KQ2MXP4D8RN",
        },
        {
          kind: 'TimesheetApproved',
          subject: 'Approved: your timesheet for Oct 19-25',
          preheader: 'Thank you.',
          paragraphs: ['Your timesheet was approved.'],
          buttonLabel: 'Open timesheet',
          sms: null,
        },
        {
          kind: 'InvoiceIssued',
          subject: 'Invoice INV-2026-0142 from Your Agency Name',
          preheader: '$12,480.00 due Nov 21, 2026.',
          paragraphs: ['Invoice INV-2026-0142 totals $12,480.00.'],
          buttonLabel: 'Pay invoice',
          sms: null,
        },
      ])
    }
    if (path === '/auth/me') {
      return json(route, {
        userId: 'u-1',
        email: 'x@example.test',
        role,
        facilityIds: [],
        ...users[role],
      })
    }
    if (path === '/message/unread-count') return json(route, { count: state.inboxRead ? 0 : 1 })
    if (path === '/message/m-1/read') {
      state.inboxRead = true
      return json(route, inboxMessage())
    }
    if (path === '/message/m-1') {
      return json(route, {
        ...inboxMessage(),
        htmlBody: '<p>Your week is approved.</p>',
        textBody: 'Your week is approved.',
      })
    }
    if (path === '/message') return json(route, paged([inboxMessage()], url))
    if (path.endsWith('/message')) return json(route, [])
    if (path === '/report/summary') {
      state.summaryRequests = [...(state.summaryRequests ?? []), url.search]
      return json(route, summary(Number(url.searchParams.get('weeks') ?? 12)))
    }
    if (path === '/assignment') {
      return json(
        route,
        paged(
          [
            {
              assignmentId: 'as-1',
              clinicianId: 'c-1',
              clinicianName: 'Casey Clinician',
              facilityId: 'f-1',
              facilityName: 'Lakeside Medical',
              startDate: weekOf().weekStart,
              endDate: '2099-01-01',
              overtimeRule: 'Weekly40',
              status: 'Active',
              title: 'Hospitalist',
            },
          ],
          url,
        ),
      )
    }
    if (path === '/facility')
      return json(route, [
        ...(role === 'Admin'
          ? [
              {
                facilityId: 'f-2',
                name: 'Harbor Clinic',
                timeZoneId: 'America/New_York',
                weekStartDay: 'Monday',
                paymentTermsDays: 30,
                isActive: true,
              },
            ]
          : []),
        {
          facilityId: 'f-1',
          name: 'Lakeside Medical',
          timeZoneId: 'America/Chicago',
          weekStartDay: 'Monday',
          paymentTermsDays: 30,
          isActive: true,
        },
      ])

    if (path === '/timesheet' && method === 'POST') {
      state.opened = true
      return json(route, sheet())
    }
    if ((path === '/timesheet' || path === '/timesheet/board') && role === 'Admin') {
      const base = {
        assignmentId: 'as-1',
        clinicianId: 'c-1',
        weekStart,
        weekEnd,
        totalPaidMinutes: 2400,
        expenseTotal: 0,
        pendingCorrectionCount: 0,
        workerType: 'W2',
        assignmentTitle: 'Locum RN',
        overtimeMinutes: 0,
        submissionCount: 1,
        billAmount: null,
      }
      const all = [
        {
          ...base,
          timesheetId: 'b-1',
          clinicianName: 'Casey Nurse',
          facilityId: 'f-1',
          facilityName: 'Lakeside Medical',
          status: 'Draft',
          submissionCount: 0,
        },
        {
          ...base,
          timesheetId: 'b-2',
          clinicianName: 'Priya Nair',
          facilityId: 'f-1',
          facilityName: 'Lakeside Medical',
          status: 'Submitted',
          assignmentTitle: 'CRNA',
          workerType: 'Contractor1099',
          submittedUtc: `${addDays(weekStart, -9)}T10:00:00`,
        },
        {
          ...base,
          timesheetId: 'b-6',
          clinicianName: 'Tom Reyes',
          facilityId: 'f-2',
          facilityName: 'Harbor Clinic',
          status: 'Submitted',
          assignmentTitle: 'PT',
          submittedUtc: `${addDays(weekStart, -2)}T10:00:00`,
        },
        {
          ...base,
          timesheetId: 'b-3',
          clinicianName: 'Luis Ortega',
          facilityId: 'f-2',
          facilityName: 'Harbor Clinic',
          status: 'Approved',
          assignmentTitle: 'RT',
          billAmount: 3120,
          overtimeMinutes: 180,
          expenseTotal: 45,
        },
        {
          ...base,
          timesheetId: 'b-4',
          clinicianName: 'Dana Whitfield',
          facilityId: 'f-2',
          facilityName: 'Harbor Clinic',
          status: 'Rejected',
          submissionCount: 2,
        },
        {
          ...base,
          timesheetId: 'b-5',
          clinicianName: 'Marcus Bell',
          facilityId: 'f-1',
          facilityName: 'Lakeside Medical',
          status: 'Invoiced',
          billAmount: 2600,
        },
      ]
      const extra = Array.from({ length: options.extraApproved ?? 0 }, (_, i) => ({
        ...base,
        timesheetId: `x-${i + 1}`,
        clinicianName: `Extra Approved ${String(i + 1).padStart(2, '0')}`,
        facilityId: 'f-1',
        facilityName: 'Lakeside Medical',
        status: 'Approved',
        weekStart: addDays(weekStart, -7 * (i + 1)),
        weekEnd: addDays(weekEnd, -7 * (i + 1)),
        totalPaidMinutes: 600,
      }))
      // The server filters before it counts; so does the fake.
      const only = url.searchParams.get('FacilityId')
      const workerType = url.searchParams.get('WorkerType')
      const wantedStatus = url.searchParams.get('Status')
      const search = url.searchParams.get('Search')?.toLowerCase()
      const current = [...all, ...extra]
        .map((t) => ({ ...t, status: state.boardStatus[t.timesheetId] ?? t.status }))
        .filter(
          (t) =>
            (!only || t.facilityId === only) &&
            (!workerType || t.workerType === workerType) &&
            (!wantedStatus || t.status === wantedStatus) &&
            (!search ||
              [t.clinicianName, t.assignmentTitle, t.facilityName].some((v) =>
                v.toLowerCase().includes(search),
              )),
        )
      if (path === '/timesheet')
        return json(route, paged(current, url, ['weekStart', 'clinicianName']))
      const size = 25
      return json(route, {
        pageSize: size,
        columns: ['Draft', 'Submitted', 'Rejected', 'Approved', 'Invoiced'].map((status) => {
          const inColumn = current.filter((t) => t.status === status)
          return {
            status,
            count: inColumn.length,
            totalPaidMinutes: inColumn.reduce((n, t) => n + t.totalPaidMinutes, 0),
            billTotal: inColumn.reduce((n, t) => n + (t.billAmount ?? 0), 0),
            items: inColumn.slice(0, size),
          }
        }),
      })
    }
    if (path === '/timesheet') {
      const wanted = url.searchParams.get('Status')
      const list = state.opened || state.status !== 'Draft' ? [sheet()] : []
      return json(route, paged(wanted ? list.filter((s) => s.status === wanted) : list, url))
    }
    const board = /^\/timesheet\/(b-\d)\/approval\/(approve|reject|remind)$/.exec(path)
    if (board && method === 'POST') {
      const [, id, action] = board
      state.boardCalls.push(`${id} ${action}`)
      // b-6 can never be decided: the server says why, and the board must roll its optimistic move back.
      if (id === 'b-6' && action !== 'remind')
        return json(route, { title: 'Conflict', detail: 'No rate is in force for that week.' }, 409)
      if (action === 'approve') state.boardStatus[id] = 'Approved'
      if (action === 'reject') state.boardStatus[id] = 'Rejected'
      return json(route, { timesheetId: id })
    }
    if (path === `/timesheet/${SHEET_ID}` && method === 'GET') return json(route, sheet())
    if (path === `/timesheet/${SHEET_ID}/entry` && method === 'POST') {
      const body = req.postDataJSON() as {
        start: string
        end: string
        unpaidBreakMinutes: number
        shiftType: string
        unit?: string
        note?: string
      }
      state.entries.push({
        shiftEntryId: `e-${state.entries.length + 1}`,
        timesheetId: SHEET_ID,
        start: body.start,
        end: body.end,
        unpaidBreakMinutes: body.unpaidBreakMinutes,
        paidMinutes: paid(body.start, body.end, body.unpaidBreakMinutes),
        shiftType: body.shiftType,
        unit: body.unit ?? null,
        note: body.note ?? null,
        adjustsEntryId: null,
        isVoid: false,
        correctionStatus: 'NotApplicable',
        adjustmentReason: null,
      })
      return json(route, state.entries.at(-1), 201)
    }
    if (path === `/timesheet/${SHEET_ID}/entries/bulk` && method === 'POST') {
      const body = req.postDataJSON() as {
        add: { start: string; end: string; unpaidBreakMinutes: number; shiftType: string }[]
        update: unknown[]
        deleteIds: string[]
      }
      const added = body.add.map((b) => ({
        shiftEntryId: `e-${state.entries.length + 1}`,
        timesheetId: SHEET_ID,
        start: b.start,
        end: b.end,
        unpaidBreakMinutes: b.unpaidBreakMinutes,
        paidMinutes: paid(b.start, b.end, b.unpaidBreakMinutes),
        shiftType: b.shiftType,
        unit: null,
        note: null,
        adjustsEntryId: null,
        isVoid: false,
        correctionStatus: 'NotApplicable',
        adjustmentReason: null,
      }))
      state.entries.push(...added)
      return json(route, { added, updated: [], deletedIds: body.deleteIds })
    }
    if (path === `/timesheet/${SHEET_ID}/copy-previous` && method === 'POST')
      return json(route, { copied: [], skipped: [], nothingToCopy: true })
    if (/^\/assignment\/[^/]+\/shift-template$/.test(path)) return json(route, [])
    if (path === `/timesheet/${SHEET_ID}/submit`) {
      state.status = 'Submitted'
      return json(route, sheet())
    }
    if (path === `/timesheet/${SHEET_ID}/document` && method === 'GET')
      return json(route, state.scans)
    if (path === `/timesheet/${SHEET_ID}/document` && method === 'POST') {
      const scan = {
        documentId: `d-${state.scans.length + 1}`,
        fileName: 'week.png',
        contentType: 'image/png',
        sizeBytes: 2048,
        extractionStatus: 'Succeeded',
        extractionMessage:
          'Suggested hours are shown for you to check. Nothing is saved until you press Save.',
        suggestion: {
          signerName: 'Pat Lee',
          notes: null,
          shifts: [
            {
              date: weekOf().weekStart,
              start: '07:00',
              end: '19:30',
              breakMinutes: 30,
              unit: 'ICU',
              confidence: 0.6,
              uncertainFields: ['end'],
            },
          ],
        },
      }
      state.scans.push(scan)
      return json(route, scan, 201)
    }
    if (path.startsWith(`/timesheet/${SHEET_ID}/document/`) && method === 'GET')
      return route.fulfill({
        status: 200,
        contentType: 'image/png',
        body: Buffer.from(PIXEL, 'base64'),
      })
    if (path === '/clock' && method === 'GET') return json(route, clockStatus())
    if (path === '/clock/punch' && method === 'POST') {
      const body = req.postDataJSON() as { kind: string }
      state.clock.punches.push(body.kind)
      if (body.kind === 'ClockIn') state.clock.clockedIn = true
      if (body.kind === 'BreakStart') state.clock.onBreak = true
      if (body.kind === 'BreakEnd') state.clock.onBreak = false
      if (body.kind === 'ClockOut') {
        state.clock.clockedIn = false
        state.clock.onBreak = false
        return json(route, {
          ...clockStatus(),
          shiftEntry: {
            shiftEntryId: 'e-clock',
            timesheetId: SHEET_ID,
            start: '2026-10-06T07:00:00',
            end: '2026-10-06T15:30:00',
            unpaidBreakMinutes: 30,
            paidMinutes: 480,
            shiftType: 'Regular',
            unit: null,
            note: null,
            adjustsEntryId: null,
            isVoid: false,
            correctionStatus: 'NotApplicable',
            adjustmentReason: null,
          },
        })
      }
      return json(route, clockStatus())
    }
    if (/^\/clock\/timesheet\//.test(path)) return json(route, [])
    if (path === `/timesheet/${SHEET_ID}/expense`) return json(route, [])
    if (path === `/timesheet/${SHEET_ID}/attestation`) return json(route, [])
    if (path === `/timesheet/${SHEET_ID}/approval/event`) return json(route, [])
    if (path === `/timesheet/${SHEET_ID}/approval/approve`) {
      state.status = 'Approved'
      return json(route, sheet())
    }

    if (path === `/approval-link/${TOKEN}` && method === 'GET') {
      return state.linkUsed ? json(route, { title: 'Not Found' }, 404) : json(route, sheet())
    }
    if (path === `/approval-link/${TOKEN}/approve`) {
      state.linkUsed = true
      state.status = 'Approved'
      return json(route, sheet())
    }
    if (path.startsWith('/approval-link/')) return json(route, { title: 'Not Found' }, 404)

    if (path === '/invoice' && method === 'GET' && role === 'Admin') {
      const base = { facilityId: 'f-1', periodStart: weekStart, periodEnd: weekEnd, total: 1300 }
      const rows = [
        {
          ...base,
          invoiceId: 'inv-5',
          facilityName: 'Harbor Clinic',
          status: 'Draft',
          invoiceNumber: null,
        },
        {
          ...base,
          invoiceId: 'inv-2',
          facilityName: 'Lakeside Medical',
          status: 'Issued',
          invoiceNumber: 'INV-2026-00007',
          dueDate: addDays(today, -10),
        },
        {
          ...base,
          invoiceId: 'inv-6',
          facilityName: 'Lakeside Medical',
          status: 'Issued',
          invoiceNumber: 'INV-2026-00008',
          dueDate: addDays(today, 12),
        },
        {
          ...base,
          invoiceId: 'inv-3',
          facilityName: 'Lakeside Medical',
          status: 'Paid',
          invoiceNumber: 'INV-2026-00006',
          dueDate: addDays(today, -30),
        },
        {
          ...base,
          invoiceId: 'inv-4',
          facilityName: 'Harbor Clinic',
          status: 'Void',
          invoiceNumber: 'INV-2026-00005',
        },
      ].map((r) => {
        const status = state.invoiceStatus[r.invoiceId] ?? r.status
        const issuedNow = r.invoiceId === 'inv-5' && status === 'Issued'
        return { ...r, status, invoiceNumber: issuedNow ? 'INV-2026-00009' : r.invoiceNumber }
      })
      const wanted = url.searchParams.get('Status')
      return json(
        route,
        paged(wanted ? rows.filter((r) => r.status === wanted) : rows, url, ['total', 'status']),
      )
    }
    const money = /^\/invoice\/(inv-\d)\/(issue|paid|pdf)$/.exec(path)
    if (money && role === 'Admin') {
      const [, id, action] = money
      state.moneyCalls.push(`${id} ${action}`)
      if (action === 'pdf')
        return route.fulfill({ status: 200, contentType: 'application/pdf', body: '%PDF-1.4' })
      state.invoiceStatus[id] = action === 'issue' ? 'Issued' : 'Paid'
      return json(route, {
        invoiceId: id,
        status: state.invoiceStatus[id],
        invoiceNumber: 'INV-2026-00009',
      })
    }
    if (path === '/payroll-batch' && method === 'GET') {
      const base = {
        clinicianCount: 3,
        periodStart: addDays(weekStart, -13),
        periodEnd: addDays(weekStart, -7),
      }
      return json(
        route,
        paged(
          [
            {
              ...base,
              payrollBatchId: 'pb-2',
              status: 'Draft',
              payDate: null,
              totalAmount: 6200,
              totalMinutes: 9000,
              lineCount: 7,
              w2Amount: 6200,
              contractor1099Amount: 0,
            },
            {
              ...base,
              payrollBatchId: 'pb-1',
              status: 'Exported',
              payDate: addDays(today, -3),
              exportFileName: 'payroll-20261005.csv',
              totalAmount: 10100,
              totalMinutes: 15300,
              lineCount: 12,
              w2Amount: 8000,
              contractor1099Amount: 2100,
            },
          ],
          url,
          ['periodStart', 'payDate', 'status'],
        ),
      )
    }
    if (path === '/payroll-batch/pb-1/csv') {
      state.moneyCalls.push('pb-1 csv')
      return route.fulfill({ status: 200, contentType: 'text/csv', body: 'a,b\n1,2\n' })
    }
    if (path === '/invoice' && method === 'GET') {
      return json(route, paged(state.invoice ? [{ ...invoice(), lines: undefined }] : [], url))
    }
    if (path === '/invoice' && method === 'POST') {
      state.invoice = { status: 'Draft', number: null }
      return json(route, invoice(), 201)
    }
    if (path === '/audit') {
      state.auditCalls.push(url.search)
      const entry = (id: string, action: string, summary: string, changes: unknown[] = []) => ({
        entryId: id,
        occurredUtc: '2026-10-06T14:00:00',
        actorName: 'Alex Admin',
        actorRole: 'Admin',
        ipAddress: '203.0.113.7',
        source: 'Change',
        entityKind: 'RateCard',
        entityId: 'rc-1',
        action,
        summary,
        changes,
      })
      const items = [
        entry('c1', 'Rate card changed', 'Changed rate card "Standard".', [
          { field: 'Regular bill rate', before: '70.00', after: '72.50' },
        ]),
        entry('c2', 'Invoice issued', 'Issued invoice INV-2026-00009.'),
      ]
      return json(route, {
        items,
        search: null,
        order: null,
        totalItems: items.length,
        pageNumber: 1,
        pageSize: 25,
        totalPages: 1,
        sortableFields: [],
        noCount: false,
        noCountLookAhead: 0,
        isLastPage: true,
      })
    }
    if (path === '/invoice/inv-1') return json(route, invoice())
    if (path === '/invoice/inv-1/issue') {
      state.invoice = { status: 'Issued', number: 'INV-2026-00001' }
      state.status = 'Invoiced'
      return json(route, invoice())
    }

    return json(route, { title: `No fake for ${method} ${path}` }, 501)
  })

  return { state, today, weekStart }
}
