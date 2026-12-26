import {
  keepPreviousData,
  useMutation,
  useQueries,
  useQuery,
  useQueryClient,
} from '@tanstack/react-query'
import * as api from './api'
import type {
  AssignmentFilter,
  ExpiringCredentialFilter,
  PayrollBatchLineFilter,
  AuditFilter,
  InvoiceFilter,
  MessageFilter,
  PayrollBatchFilter,
  PortalListFilter,
  TimesheetBoardFilter,
  TimesheetListItem,
  TimesheetStatus,
  TimesheetFilter,
  UserFilter,
} from './api'
import { BOARD_STATUSES } from './board'

/**
 * The one place components get server data (standards.md §26): hooks over a single `queryKeys` factory.
 * Components never call `fetch` and never copy server data into `useState`.
 */
export const queryKeys = {
  facilities: ['facilities'] as const,
  facilityApprovers: (facilityId: string) => ['facility-approvers', facilityId] as const,
  delegations: ['delegations'] as const,
  delegateCandidates: ['delegate-candidates'] as const,
  assignments: (filter?: AssignmentFilter) => ['assignments', filter ?? {}] as const,
  assignment: (id: string) => ['assignment', id] as const,
  accountManagers: ['account-managers'] as const,
  audit: (filter?: AuditFilter) => ['audit', filter ?? {}] as const,
  invoiceLineSource: (invoiceId: string, lineId: string) =>
    ['invoice-line-source', invoiceId, lineId] as const,
  overtimeRules: ['overtime-rules'] as const,
  overtimeDefault: (state?: string | null) => ['overtime-default', state ?? ''] as const,
  overtimeHistory: (id: string) => ['overtime-history', id] as const,
  gsaLimit: (assignmentId: string, date: string) => ['gsa-limit', assignmentId, date] as const,
  rateCards: (assignmentId: string) => ['rate-cards', assignmentId] as const,
  timesheets: (filter?: TimesheetFilter) => ['timesheets', 'list', filter ?? {}] as const,
  timesheetBoard: (filter?: TimesheetBoardFilter) => ['timesheets', 'board', filter ?? {}] as const,
  timesheet: (id: string) => ['timesheet', id] as const,
  timesheetPay: (id: string) => ['timesheet', id, 'pay'] as const,
  expenses: (id: string) => ['timesheet', id, 'expenses'] as const,
  clock: ['clock'] as const,
  timesheetPunches: (id: string) => ['timesheet', id, 'punches'] as const,
  timesheetDocuments: (id: string) => ['timesheet', id, 'documents'] as const,
  timesheetDocumentFile: (id: string, documentId: string) =>
    ['timesheet', id, 'document', documentId] as const,
  mileageQuote: (id: string, date: string) => ['timesheet', id, 'mileage-quote', date] as const,
  receipt: (id: string, receiptId: string) => ['timesheet', id, 'receipt', receiptId] as const,
  mileageRates: ['mileage-rates'] as const,
  expenseRules: (facilityId: string) => ['expense-rules', facilityId] as const,
  clinicians: ['clinicians'] as const,
  credentialTypes: ['credential-types'] as const,
  credentials: (clinicianId: string) => ['credentials', clinicianId] as const,
  expiringCredentials: (filter?: ExpiringCredentialFilter) =>
    ['credentials-expiring', filter ?? {}] as const,
  facilityRequirements: (facilityId: string) =>
    ['credential-requirements', 'facility', facilityId] as const,
  assignmentRequirements: (assignmentId: string) =>
    ['credential-requirements', 'assignment', assignmentId] as const,
  flags: (id: string) => ['timesheet', id, 'flags'] as const,
  payrollLayouts: ['payroll-layouts'] as const,
  payrollPreview: (id: string, layout: string) => ['payroll-preview', id, layout] as const,
  payrollExportSetting: ['payroll-export-setting'] as const,
  approvalEvents: (id: string) => ['timesheet', id, 'events'] as const,
  attestations: (id: string) => ['timesheet', id, 'attestations'] as const,
  linkTimesheet: (token: string) => ['approval-link', token] as const,
  invoices: (filter?: InvoiceFilter) => ['invoices', filter ?? {}] as const,
  invoice: (id: string) => ['invoice', id] as const,
  facilityBilling: (id: string) => ['facility-billing', id] as const,
  invoicePdf: (id: string, status: string) => ['invoice', id, 'pdf', status] as const,
  reportSummary: (weeks: number) => ['report-summary', weeks] as const,
  payrollBatches: (filter?: PayrollBatchFilter) => ['payroll-batches', filter ?? {}] as const,
  payrollBatch: (id: string) => ['payroll-batch', id] as const,
  payrollBatchLines: (id: string, filter?: PayrollBatchLineFilter) =>
    ['payroll-batch', id, 'lines', filter ?? {}] as const,
  messages: (filter?: MessageFilter) => ['messages', filter ?? {}] as const,
  message: (id: string) => ['message', id] as const,
  unreadCount: ['unread-count'] as const,
  shiftTemplates: (assignmentId: string) => ['shift-templates', assignmentId] as const,
  timesheetMessages: (id: string) => ['timesheet', id, 'messages'] as const,
  notificationSettings: ['notification-settings'] as const,
  users: (filter?: UserFilter) => ['users', filter ?? {}] as const,
  inviteInfo: (token: string) => ['invite', token] as const,
  resetInfo: (token: string) => ['password-reset', token] as const,
}

// ---- reads ---------------------------------------------------------------------------------------------------------
export const useReportSummary = (weeks: number) =>
  useQuery({
    queryKey: queryKeys.reportSummary(weeks),
    queryFn: () => api.fetchReportSummary(weeks),
  })
export const useFacilities = () =>
  useQuery({ queryKey: queryKeys.facilities, queryFn: api.fetchFacilities })
export const useAssignments = (filter?: AssignmentFilter) =>
  useQuery({
    queryKey: queryKeys.assignments(filter),
    queryFn: () => api.fetchAssignments(filter),
    placeholderData: keepPreviousData,
  })
/** Assignments for a picker or a clinician's own short list: one request for the API's largest page, as a plain array. */
export const useAssignmentChoices = () =>
  useQuery({
    queryKey: queryKeys.assignments({ PageNumber: 1, PageSize: 100 }),
    queryFn: () => api.fetchAssignments({ PageNumber: 1, PageSize: 100 }),
    select: (page) => page.items,
  })
export const useAccountManagers = () =>
  useQuery({ queryKey: queryKeys.accountManagers, queryFn: api.fetchAccountManagers })
export const useAssignment = (id: string) =>
  useQuery({
    queryKey: queryKeys.assignment(id),
    queryFn: () => api.fetchAssignment(id),
    enabled: id !== '',
  })
export const useOvertimeRules = () =>
  useQuery({
    queryKey: queryKeys.overtimeRules,
    queryFn: api.fetchOvertimeRules,
    staleTime: Infinity,
  })
/** The endpoint needs AssignmentManage, so only a caller who holds it may ask; for everyone else it would be a 403 on every visit. */
export const useOvertimeDefault = (state: string | null | undefined, enabled = true) =>
  useQuery({
    queryKey: queryKeys.overtimeDefault(state),
    queryFn: () => api.fetchOvertimeDefault(state),
    enabled,
  })
export const useOvertimeHistory = (id: string) =>
  useQuery({ queryKey: queryKeys.overtimeHistory(id), queryFn: () => api.fetchOvertimeHistory(id) })
export const useUpdateAssignment = () =>
  useInvalidating(
    (a: { id: string; body: api.SaveAssignment }) => api.updateAssignment(a.id, a.body),
    ['assignments', 'assignment', 'overtime-history'],
  )
export const useGsaLimit = (assignmentId: string, date: string, enabled: boolean) =>
  useQuery({
    queryKey: queryKeys.gsaLimit(assignmentId, date),
    queryFn: () => api.fetchGsaLimit(assignmentId, date),
    enabled,
  })
export const useRateCards = (assignmentId: string) =>
  useQuery({
    queryKey: queryKeys.rateCards(assignmentId),
    queryFn: () => api.fetchRateCards(assignmentId),
  })
// Paged lists keep the page on screen while the next one loads, so turning a page or sorting does not blank the table.
export const useTimesheets = (filter?: TimesheetFilter, enabled = true) =>
  useQuery({
    queryKey: queryKeys.timesheets(filter),
    queryFn: () => api.fetchTimesheets(filter),
    enabled,
    placeholderData: keepPreviousData,
  })
export const useTimesheetBoard = (filter?: TimesheetBoardFilter) =>
  useQuery({
    queryKey: queryKeys.timesheetBoard(filter),
    queryFn: () => api.fetchTimesheetBoard(filter),
    placeholderData: keepPreviousData,
  })
/**
 * The further pages of board columns that the person has asked for with "Load more" (`pages` is how many pages of each status are loaded;
 * page 1 comes with the board itself). Gives the extra cards by status, and whether any page is still on its way or failed.
 */
export const useBoardColumnPages = (
  filter: TimesheetBoardFilter,
  pages: Partial<Record<TimesheetStatus, number>>,
  pageSize: number,
) => {
  const requests = BOARD_STATUSES.flatMap((status) =>
    Array.from({ length: Math.max(0, (pages[status] ?? 1) - 1) }, (_, i) => ({
      status,
      request: {
        ...filter,
        Status: status,
        PageNumber: i + 2,
        PageSize: pageSize,
      } as TimesheetFilter,
    })),
  )
  return useQueries({
    queries: requests.map(({ request }) => ({
      queryKey: queryKeys.timesheets(request),
      queryFn: () => api.fetchTimesheets(request),
    })),
    combine: (results) => {
      const items: Partial<Record<TimesheetStatus, TimesheetListItem[]>> = {}
      results.forEach((r, i) => {
        const status = requests[i].status
        items[status] = [...(items[status] ?? []), ...(r.data?.items ?? [])]
      })
      return {
        items,
        isPending: results.some((r) => r.isPending),
        error: results.find((r) => r.isError)?.error ?? null,
      }
    },
  })
}
export const useTimesheet = (id: string) =>
  useQuery({ queryKey: queryKeys.timesheet(id), queryFn: () => api.fetchTimesheet(id) })
export const useTimesheetPay = (id: string, enabled: boolean) =>
  useQuery({
    queryKey: queryKeys.timesheetPay(id),
    queryFn: () => api.fetchTimesheetPay(id),
    enabled,
  })
export const useClock = () => useQuery({ queryKey: queryKeys.clock, queryFn: api.fetchClock })
export const useTimesheetPunches = (id: string) =>
  useQuery({
    queryKey: queryKeys.timesheetPunches(id),
    queryFn: () => api.fetchTimesheetPunches(id),
  })
/** The scans attached to a week, with any hours the reader suggested from them. */
export const useTimesheetDocuments = (id: string) =>
  useQuery({
    queryKey: queryKeys.timesheetDocuments(id),
    queryFn: () => api.fetchTimesheetDocuments(id),
  })
/** A scan's file, fetched with the token and shown through an object URL. */
export const useTimesheetDocumentFile = (id: string, documentId: string) =>
  useQuery({
    queryKey: queryKeys.timesheetDocumentFile(id, documentId),
    queryFn: () => api.fetchTimesheetDocumentFile(id, documentId),
    staleTime: Infinity,
  })
export const useExpenses = (id: string) =>
  useQuery({ queryKey: queryKeys.expenses(id), queryFn: () => api.fetchExpenses(id) })
/** The per-mile pay rate for a date, so the form can show miles times rate before the server prices it. */
export const useMileageQuote = (id: string, date: string, enabled: boolean) =>
  useQuery({
    queryKey: queryKeys.mileageQuote(id, date),
    queryFn: () => api.fetchMileageQuote(id, date),
    enabled: enabled && date !== '',
    staleTime: 5 * 60_000,
  })
/** A receipt file, fetched once for its thumbnail. */
export const useReceiptFile = (id: string, expenseId: string, receiptId: string) =>
  useQuery({
    queryKey: queryKeys.receipt(id, receiptId),
    queryFn: () => api.fetchReceipt(id, expenseId, receiptId),
    staleTime: Infinity,
  })
export const useMileageRates = () =>
  useQuery({ queryKey: queryKeys.mileageRates, queryFn: api.fetchMileageRates })
export const useExpenseRules = (facilityId: string) =>
  useQuery({
    queryKey: queryKeys.expenseRules(facilityId),
    queryFn: () => api.fetchExpenseRules(facilityId),
    enabled: facilityId !== '',
  })
export const useAttestations = (id: string) =>
  useQuery({ queryKey: queryKeys.attestations(id), queryFn: () => api.fetchAttestations(id) })
export const useFlags = (id: string, enabled = true) =>
  useQuery({ queryKey: queryKeys.flags(id), queryFn: () => api.fetchFlags(id), enabled })
export const useApprovalEvents = (id: string) =>
  useQuery({ queryKey: queryKeys.approvalEvents(id), queryFn: () => api.fetchApprovalEvents(id) })
export const useLinkTimesheet = (token: string) =>
  useQuery({
    queryKey: queryKeys.linkTimesheet(token),
    queryFn: () => api.fetchLinkTimesheet(token),
    retry: false,
  })
export const useInvoices = (filter?: InvoiceFilter) =>
  useQuery({
    queryKey: queryKeys.invoices(filter),
    queryFn: () => api.fetchInvoices(filter),
    placeholderData: keepPreviousData,
  })
export const useInvoice = (id: string) =>
  useQuery({ queryKey: queryKeys.invoice(id), queryFn: () => api.fetchInvoice(id) })
export const useInvoiceLineSource = (invoiceId: string, lineId: string | null) =>
  useQuery({
    queryKey: queryKeys.invoiceLineSource(invoiceId, lineId ?? ''),
    queryFn: () => api.fetchInvoiceLineSource(invoiceId, lineId ?? ''),
    enabled: lineId !== null,
  })
/** The sample messages the public home page shows. Static for a session, so fetched once. */
export const useMessageSamples = () =>
  useQuery({
    queryKey: ['message-samples'] as const,
    queryFn: api.fetchMessageSamples,
    staleTime: Infinity,
  })

export const useFacilityPortal = (facilityId?: string) =>
  useQuery({
    queryKey: ['facility-portal', facilityId ?? 'all'] as const,
    queryFn: () => api.fetchFacilityPortal(facilityId),
  })

/** One page of one of the facility home's grids. Each grid pages on its own; the facility picks which facilities they cover. */
const portalGrid =
  <T>(name: string, fetcher: (filter: PortalListFilter) => Promise<T>) =>
  (filter: PortalListFilter) =>
    useQuery({
      queryKey: ['facility-portal', name, filter] as const,
      queryFn: () => fetcher(filter),
      placeholderData: keepPreviousData,
    })
export const usePortalWeeks = portalGrid('weeks', api.fetchPortalWeeks)
export const usePortalUnits = portalGrid('units', api.fetchPortalUnits)
export const usePortalOpenInvoices = portalGrid('open-invoices', api.fetchPortalOpenInvoices)
export const usePortalPaidInvoices = portalGrid('paid-invoices', api.fetchPortalPaidInvoices)
export const usePortalClinicians = portalGrid('clinicians', api.fetchPortalClinicians)

export const useEarnings = (enabled = true) =>
  useQuery({ queryKey: ['earnings'] as const, queryFn: api.fetchEarnings, enabled })

export const useDigest = (enabled: boolean) =>
  useQuery({ queryKey: ['digest'] as const, queryFn: api.fetchDigest, enabled })

export const useSendDigest = () => useMutation({ mutationFn: () => api.sendDigest() })

export const useAudit = (filter?: AuditFilter, enabled = true) =>
  useQuery({
    queryKey: queryKeys.audit(filter),
    queryFn: () => api.fetchAudit(filter),
    placeholderData: keepPreviousData,
    enabled,
  })
export const useDownloadAuditCsv = () =>
  useMutation({ mutationFn: (filter?: AuditFilter) => api.fetchAuditCsv(filter) })
export const useInvoicePdf = (id: string, status: string, enabled: boolean) =>
  useQuery({
    queryKey: queryKeys.invoicePdf(id, status),
    queryFn: () => api.fetchInvoicePdf(id),
    enabled,
    staleTime: Infinity,
  })
export const usePayrollBatches = (filter?: PayrollBatchFilter) =>
  useQuery({
    queryKey: queryKeys.payrollBatches(filter),
    queryFn: () => api.fetchPayrollBatches(filter),
    placeholderData: keepPreviousData,
  })
export const usePayrollBatch = (id: string) =>
  useQuery({ queryKey: queryKeys.payrollBatch(id), queryFn: () => api.fetchPayrollBatch(id) })
export const usePayrollBatchLines = (id: string, filter?: PayrollBatchLineFilter) =>
  useQuery({
    queryKey: queryKeys.payrollBatchLines(id, filter),
    queryFn: () => api.fetchPayrollBatchLines(id, filter),
    placeholderData: keepPreviousData,
  })

export const useMessages = (filter?: MessageFilter) =>
  useQuery({
    queryKey: queryKeys.messages(filter),
    queryFn: () => api.fetchMessages(filter),
    placeholderData: keepPreviousData,
  })
export const useMessage = (id: string | null) =>
  useQuery({
    queryKey: queryKeys.message(id ?? ''),
    queryFn: () => api.fetchMessage(id ?? ''),
    enabled: id !== null,
  })
/** The bell: refreshed every minute while the tab is open. */
export const useUnreadCount = (enabled = true) =>
  useQuery({
    queryKey: queryKeys.unreadCount,
    queryFn: api.fetchUnreadCount,
    enabled,
    refetchInterval: 60_000,
  })
export const useTimesheetMessages = (id: string, enabled = true) =>
  useQuery({
    queryKey: queryKeys.timesheetMessages(id),
    queryFn: () => api.fetchTimesheetMessages(id),
    enabled,
  })
export const useUsers = (filter?: UserFilter) =>
  useQuery({
    queryKey: queryKeys.users(filter),
    queryFn: () => api.fetchUsers(filter),
    placeholderData: keepPreviousData,
  })
export const useInviteInfo = (token: string) =>
  useQuery({
    queryKey: queryKeys.inviteInfo(token),
    queryFn: () => api.fetchInviteInfo(token),
    retry: false,
  })
export const useResetInfo = (token: string) =>
  useQuery({
    queryKey: queryKeys.resetInfo(token),
    queryFn: () => api.fetchPasswordResetInfo(token),
    retry: false,
  })
export const useNotificationSettings = () =>
  useQuery({ queryKey: queryKeys.notificationSettings, queryFn: api.fetchNotificationSettings })

// ---- writes: each invalidates exactly what it can have changed ------------------------------------------------------
function useInvalidating<TArgs, TResult>(
  fn: (args: TArgs) => Promise<TResult>,
  roots: (string | readonly unknown[])[],
) {
  const client = useQueryClient()
  return useMutation({
    mutationFn: fn,
    onSuccess: async () => {
      await Promise.all(
        roots.map((r) =>
          client.invalidateQueries({ queryKey: typeof r === 'string' ? [r] : [...r] }),
        ),
      )
    },
  })
}

export const useAcknowledgeFlag = () =>
  useInvalidating(
    (a: { id: string; flagId: string; note?: string }) =>
      api.acknowledgeFlag(a.id, a.flagId, a.note),
    ['timesheets', 'timesheet'],
  )

const SHEET = ['timesheets', 'timesheet', 'report-summary']
const CREDENTIALS = ['credentials', 'credentials-expiring', 'timesheet']

// A punch can create or change a shift, so it refreshes the week as well as the clock.
export const usePunchClock = () =>
  useInvalidating((body: api.SaveClockPunch) => api.punchClock(body), ['clock', ...SHEET])
export const useDiscardClock = () => useInvalidating(() => api.discardClock(), ['clock', ...SHEET])
export const useOpenTimesheet = () =>
  useInvalidating(
    (a: { assignmentId: string; date: string }) => api.openTimesheet(a.assignmentId, a.date),
    SHEET,
  )
export const useSubmitTimesheet = () =>
  useInvalidating(
    (a: { id: string; body: api.SubmitTimesheet }) => api.submitTimesheet(a.id, a.body),
    SHEET,
  )
export const useAddEntry = () =>
  useInvalidating(
    (a: { id: string; body: api.SaveShiftEntry }) => api.addEntry(a.id, a.body),
    SHEET,
  )
export const useUpdateEntry = () =>
  useInvalidating(
    (a: { id: string; entryId: string; body: api.SaveShiftEntry }) =>
      api.updateEntry(a.id, a.entryId, a.body),
    SHEET,
  )
export const useShiftTemplates = (assignmentId: string) =>
  useQuery({
    queryKey: queryKeys.shiftTemplates(assignmentId),
    queryFn: () => api.fetchShiftTemplates(assignmentId),
  })
export const useSaveShiftTemplate = () =>
  useInvalidating(
    (a: { assignmentId: string; id?: string; body: api.SaveShiftTemplate }) =>
      a.id
        ? api.updateShiftTemplate(a.assignmentId, a.id, a.body)
        : api.createShiftTemplate(a.assignmentId, a.body),
    ['shift-templates'],
  )
export const useDeleteShiftTemplate = () =>
  useInvalidating(
    (a: { assignmentId: string; id: string }) => api.deleteShiftTemplate(a.assignmentId, a.id),
    ['shift-templates'],
  )
/** The grid's one-request save. It does not invalidate: the grid holds its own rows and applies the result itself. */
export const useBulkEntries = () =>
  useMutation({
    mutationFn: (a: { id: string; body: api.SaveShiftEntries }) => api.bulkEntries(a.id, a.body),
  })
export const useCopyPrevious = () =>
  useMutation({ mutationFn: (id: string) => api.copyPreviousWeek(id) })
export const useDeleteEntry = () =>
  useInvalidating((a: { id: string; entryId: string }) => api.deleteEntry(a.id, a.entryId), SHEET)
export const useAddExpense = () =>
  useInvalidating((a: { id: string; body: api.SaveExpense }) => api.addExpense(a.id, a.body), SHEET)
export const useDeleteExpense = () =>
  useInvalidating(
    (a: { id: string; expenseId: string }) => api.deleteExpense(a.id, a.expenseId),
    SHEET,
  )
export const useUploadTimesheetDocument = () =>
  useInvalidating(
    (a: { id: string; file: File }) => api.uploadTimesheetDocument(a.id, a.file),
    ['timesheet'],
  )
export const useDeleteTimesheetDocument = () =>
  useInvalidating(
    (a: { id: string; documentId: string }) => api.deleteTimesheetDocument(a.id, a.documentId),
    ['timesheet'],
  )
export const useUploadReceipt = () =>
  useInvalidating(
    (a: { id: string; expenseId: string; file: File }) =>
      api.uploadReceipt(a.id, a.expenseId, a.file),
    SHEET,
  )
export const useDeleteReceipt = () =>
  useInvalidating(
    (a: { id: string; expenseId: string; receiptId: string }) =>
      api.deleteReceipt(a.id, a.expenseId, a.receiptId),
    SHEET,
  )
export const useRequestExpenseCorrection = () =>
  useInvalidating(
    (a: { id: string; expenseId: string; body: api.RequestExpenseCorrection }) =>
      api.requestExpenseCorrection(a.id, a.expenseId, a.body),
    SHEET,
  )
export const useRequestExpenseVoid = () =>
  useInvalidating(
    (a: { id: string; expenseId: string; reason: string }) =>
      api.requestExpenseVoid(a.id, a.expenseId, a.reason),
    SHEET,
  )
export const useWithdrawExpenseCorrection = () =>
  useInvalidating(
    (a: { id: string; correctionId: string }) =>
      api.withdrawExpenseCorrection(a.id, a.correctionId),
    SHEET,
  )
export const useApproveExpenseCorrection = () =>
  useInvalidating(
    (a: { id: string; correctionId: string }) => api.approveExpenseCorrection(a.id, a.correctionId),
    SHEET,
  )
export const useRejectExpenseCorrection = () =>
  useInvalidating(
    (a: { id: string; correctionId: string; reason: string }) =>
      api.rejectExpenseCorrection(a.id, a.correctionId, a.reason),
    SHEET,
  )
export const useCreateMileageRate = () =>
  useInvalidating(
    (body: api.SaveMileageRate) => api.createMileageRate(body),
    [queryKeys.mileageRates],
  )
export const useDeleteMileageRate = () =>
  useInvalidating((id: string) => api.deleteMileageRate(id), [queryKeys.mileageRates])
export const useSaveExpenseRules = () => {
  const client = useQueryClient()
  return useMutation({
    mutationFn: (a: { facilityId: string; body: api.SaveExpenseRules }) =>
      api.saveExpenseRules(a.facilityId, a.body),
    onSuccess: (data) => client.setQueryData(queryKeys.expenseRules(data.facilityId), data),
  })
}
export const useApproveTimesheet = () =>
  useInvalidating(
    (a: { id: string; body?: api.ApproveTimesheet }) => api.approveTimesheet(a.id, a.body),
    SHEET,
  )
export const useRejectTimesheet = () =>
  useInvalidating((a: { id: string; reason: string }) => api.rejectTimesheet(a.id, a.reason), SHEET)
export const useRequestCorrection = () =>
  useInvalidating(
    (a: { id: string; body: Parameters<typeof api.requestCorrection>[1] }) =>
      api.requestCorrection(a.id, a.body),
    SHEET,
  )
export const useRequestVoid = () =>
  useInvalidating(
    (a: { id: string; entryId: string; reason: string }) =>
      api.requestVoid(a.id, a.entryId, a.reason),
    SHEET,
  )
export const useWithdrawCorrection = () =>
  useInvalidating(
    (a: { id: string; entryId: string }) => api.withdrawCorrection(a.id, a.entryId),
    SHEET,
  )
export const useApproveCorrection = () =>
  useInvalidating(
    (a: { id: string; entryId: string }) => api.approveCorrection(a.id, a.entryId),
    SHEET,
  )
export const useRejectCorrection = () =>
  useInvalidating(
    (a: { id: string; entryId: string; reason: string }) =>
      api.rejectCorrection(a.id, a.entryId, a.reason),
    SHEET,
  )

// A decision spends the link, so refetching the timesheet through it would 404 and hide the confirmation.
const NO_REFETCH: string[] = []
export const useApproveByLink = (token: string) =>
  useInvalidating((body: api.ApproveTimesheet) => api.approveByLink(token, body), NO_REFETCH)
export const useRejectByLink = (token: string) =>
  useInvalidating(
    (reason: string) => api.rejectByLink(token, reason),
    [queryKeys.linkTimesheet(token)],
  )

const INVOICE = ['invoices', 'invoice', 'timesheets', 'timesheet', 'report-summary']
export const useCreateInvoiceDraft = () => useInvalidating(api.createInvoiceDraft, INVOICE)
export const useRebuildInvoice = () => useInvalidating(api.rebuildInvoice, INVOICE)
export const useDeleteInvoiceDraft = () => useInvalidating(api.deleteInvoiceDraft, INVOICE)
export const useIssueInvoice = () => useInvalidating(api.issueInvoice, INVOICE)
export const useSendInvoice = () => useInvalidating(api.sendInvoice, INVOICE)
export const useVoidInvoice = () =>
  useInvalidating((a: { id: string; reason: string }) => api.voidInvoice(a.id, a.reason), INVOICE)
export const useRecordInvoicePayment = () => useInvalidating(api.recordInvoicePayment, INVOICE)
export const useDeleteInvoicePayment = () => useInvalidating(api.deleteInvoicePayment, INVOICE)
export const useDownloadAccountingExport = () =>
  useMutation({ mutationFn: api.fetchAccountingExport })
export const useFacilityBilling = (facilityId: string) =>
  useQuery({
    queryKey: queryKeys.facilityBilling(facilityId),
    queryFn: () => api.fetchFacilityBilling(facilityId),
    enabled: facilityId !== '',
  })
export const useSaveFacilityBilling = () =>
  useInvalidating(api.saveFacilityBilling, ['facility-billing', 'invoices', 'invoice'])

const PAYROLL = ['payroll-batches', 'payroll-batch', 'timesheets', 'timesheet', 'report-summary']
export const useCreatePayrollBatch = () => useInvalidating(api.createPayrollBatch, PAYROLL)
export const useRebuildPayrollBatch = () => useInvalidating(api.rebuildPayrollBatch, PAYROLL)
export const useDeletePayrollBatch = () => useInvalidating(api.deletePayrollBatch, PAYROLL)
export const useExportPayrollBatch = () =>
  useInvalidating(
    (a: { id: string; layout?: string }) => api.exportPayrollBatch(a.id, a.layout),
    PAYROLL,
  )

export const useCreateRateCard = () =>
  useInvalidating(
    (a: { assignmentId: string; body: api.SaveRateCard }) =>
      api.createRateCard(a.assignmentId, a.body),
    ['rate-cards'],
  )
export const useDeleteRateCard = () =>
  useInvalidating(
    (a: { assignmentId: string; rateCardId: string }) =>
      api.deleteRateCard(a.assignmentId, a.rateCardId),
    ['rate-cards'],
  )

export const useDownloadTimesheetBackup = () =>
  useMutation({ mutationFn: (id: string) => api.fetchTimesheetBackupPdf(id) })
export const useDownloadInvoiceBackup = () =>
  useMutation({ mutationFn: (id: string) => api.fetchInvoiceBackupPdf(id) })
export const useDownloadInvoicePdf = () =>
  useMutation({ mutationFn: (id: string) => api.fetchInvoicePdf(id) })

export const useDownloadPayrollCsv = () =>
  useMutation({
    mutationFn: (a: { id: string; layout?: string }) => api.fetchPayrollCsv(a.id, a.layout),
  })
export const usePayrollLayouts = () =>
  useQuery({
    queryKey: queryKeys.payrollLayouts,
    queryFn: api.fetchPayrollLayouts,
    staleTime: Infinity,
  })
export const usePayrollPreview = (id: string, layout: string, enabled = true) =>
  useQuery({
    queryKey: queryKeys.payrollPreview(id, layout),
    queryFn: () => api.fetchPayrollPreview(id, layout),
    enabled,
  })
export const usePayrollExportSetting = () =>
  useQuery({ queryKey: queryKeys.payrollExportSetting, queryFn: api.fetchPayrollExportSetting })
export const useSavePayrollExportSetting = () =>
  useInvalidating(api.savePayrollExportSetting, ['payroll-export-setting', 'payroll-preview'])
export const useUpdateClinician = () =>
  useInvalidating(
    (a: { id: string; body: api.SaveClinician }) => api.updateClinician(a.id, a.body),
    ['clinicians', 'payroll-preview'],
  )

export const useMarkMessageRead = () =>
  useInvalidating((id: string) => api.markMessageRead(id), ['messages', 'message', 'unread-count'])
export const useSaveNotificationSettings = () =>
  useInvalidating(
    (body: api.UpdateNotificationSettings) => api.saveNotificationSettings(body),
    ['notification-settings'],
  )

// Account administration: each call returns the changed user, so the list is refreshed.
export const useCreateUser = () =>
  useInvalidating((body: api.CreateUser) => api.createUser(body), ['users'])
export const useUpdateUser = () =>
  useInvalidating(
    (a: { id: string; body: api.UpdateUser }) => api.updateUser(a.id, a.body),
    ['users'],
  )
export const useResendInvite = () =>
  useInvalidating((id: string) => api.resendInvite(id), ['users'])
export const useRevokeInvite = () =>
  useInvalidating((id: string) => api.revokeInvite(id), ['users'])
export const useSendUserPasswordReset = () =>
  useInvalidating((id: string) => api.sendUserPasswordReset(id), ['users'])
export const useUnlockUser = () => useInvalidating((id: string) => api.unlockUser(id), ['users'])
export const useFacilityApprovers = (facilityId: string) =>
  useQuery({
    queryKey: queryKeys.facilityApprovers(facilityId),
    queryFn: () => api.fetchFacilityApprovers(facilityId),
    enabled: facilityId !== '',
  })
export const useSetApproverRank = () =>
  useInvalidating(
    (a: { facilityId: string; userId: string; isBackup: boolean }) =>
      api.addFacilityApprover(a.facilityId, a.userId, a.isBackup),
    ['facility-approvers', 'users'],
  )
export const useSaveFacility = () =>
  useInvalidating(
    (a: { facilityId: string; body: api.SaveFacility }) => api.saveFacility(a.facilityId, a.body),
    ['facilities'],
  )
export const useDelegations = () =>
  useQuery({ queryKey: queryKeys.delegations, queryFn: api.fetchDelegations })
export const useDelegateCandidates = () =>
  useQuery({ queryKey: queryKeys.delegateCandidates, queryFn: api.fetchDelegateCandidates })
export const useCreateDelegation = () =>
  useInvalidating((body: api.CreateDelegation) => api.createDelegation(body), ['delegations'])
export const useDeleteDelegation = () =>
  useInvalidating((id: string) => api.deleteDelegation(id), ['delegations'])
export const useApproveMany = () =>
  useInvalidating(
    (a: { ids: string[]; fullName?: string }) => api.approveMany(a.ids, a.fullName),
    SHEET,
  )
export const useSetApproverFacilities = () =>
  useInvalidating(
    async (a: { userId: string; add: string[]; remove: string[] }) => {
      for (const facilityId of a.add) await api.addFacilityApprover(facilityId, a.userId)
      for (const facilityId of a.remove) await api.removeFacilityApprover(facilityId, a.userId)
    },
    ['users', 'facilities'],
  )

// Anonymous account flows: none of these touch cached server data.
export const useRequestPasswordReset = () =>
  useMutation({ mutationFn: (email: string) => api.requestPasswordReset(email) })
export const useRequestSignInLink = () =>
  useMutation({ mutationFn: (email: string) => api.requestSignInLink(email) })
export const useResetPassword = () =>
  useMutation({
    mutationFn: (a: { token: string; newPassword: string }) =>
      api.resetPassword(a.token, a.newPassword),
  })
export const useAcceptInvite = () =>
  useMutation({
    mutationFn: (a: { token: string; password: string }) => api.acceptInvite(a.token, a.password),
  })
export const useRedeemSignInLink = () =>
  useMutation({ mutationFn: (token: string) => api.redeemSignInLink(token) })
export const useChangePassword = () =>
  useMutation({
    mutationFn: (a: { current: string; next: string }) => api.changePassword(a.current, a.next),
  })
export const useUpdateProfile = () => {
  const client = useQueryClient()
  return useMutation({
    mutationFn: (displayName: string) => api.updateProfile(displayName),
    onSuccess: () => client.invalidateQueries({ queryKey: ['me'] }),
  })
}

// ---- credentials ---------------------------------------------------------------------------------------------------
export const useClinicians = (enabled = true) =>
  useQuery({ queryKey: queryKeys.clinicians, queryFn: api.fetchClinicians, enabled })
export const useCredentialTypes = () =>
  useQuery({ queryKey: queryKeys.credentialTypes, queryFn: api.fetchCredentialTypes })
export const useClinicianCredentials = (clinicianId: string) =>
  useQuery({
    queryKey: queryKeys.credentials(clinicianId),
    queryFn: () => api.fetchClinicianCredentials(clinicianId),
    enabled: clinicianId !== '',
  })
export const useExpiringCredentials = (filter?: ExpiringCredentialFilter, enabled = true) =>
  useQuery({
    queryKey: queryKeys.expiringCredentials(filter),
    queryFn: () => api.fetchExpiringCredentials(filter),
    placeholderData: keepPreviousData,
    enabled,
  })
export const useFacilityRequirements = (facilityId: string) =>
  useQuery({
    queryKey: queryKeys.facilityRequirements(facilityId),
    queryFn: () => api.fetchFacilityRequirements(facilityId),
    enabled: facilityId !== '',
  })
export const useAssignmentRequirements = (assignmentId: string) =>
  useQuery({
    queryKey: queryKeys.assignmentRequirements(assignmentId),
    queryFn: () => api.fetchAssignmentRequirements(assignmentId),
    enabled: assignmentId !== '',
  })
export const useSaveCredentialType = () =>
  useInvalidating(
    (a: { id?: string; body: api.SaveCredentialType }) =>
      a.id ? api.updateCredentialType(a.id, a.body) : api.createCredentialType(a.body),
    [queryKeys.credentialTypes],
  )
export const useAddCredential = () =>
  useInvalidating(
    (a: { clinicianId: string; body: api.SaveCredential }) =>
      api.addCredential(a.clinicianId, a.body),
    CREDENTIALS,
  )
export const useUpdateCredential = () =>
  useInvalidating(
    (a: { id: string; body: api.SaveCredential }) => api.updateCredential(a.id, a.body),
    CREDENTIALS,
  )
export const useDeleteCredential = () =>
  useInvalidating((id: string) => api.deleteCredential(id), CREDENTIALS)
export const useVerifyCredential = () =>
  useInvalidating((id: string) => api.verifyCredential(id), CREDENTIALS)
export const useUploadCredentialDocument = () =>
  useInvalidating(
    (a: { id: string; file: File }) => api.uploadCredentialDocument(a.id, a.file),
    CREDENTIALS,
  )
export const useSaveFacilityRequirements = () =>
  useInvalidating(
    (a: { facilityId: string; body: api.SaveCredentialRequirements }) =>
      api.saveFacilityRequirements(a.facilityId, a.body),
    ['credential-requirements', 'timesheet', 'facilities'],
  )
export const useSaveAssignmentRequirements = () =>
  useInvalidating(
    (a: { assignmentId: string; body: api.SaveCredentialRequirements }) =>
      api.saveAssignmentRequirements(a.assignmentId, a.body),
    ['credential-requirements', 'timesheet'],
  )
export const useOverrideCredentialGate = () =>
  useInvalidating(
    (a: { id: string; reason: string }) => api.overrideCredentialGate(a.id, a.reason),
    ['timesheet', 'timesheets'],
  )
