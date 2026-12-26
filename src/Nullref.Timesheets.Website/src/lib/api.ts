import type { components, paths } from './api-schema'

/**
 * Every wire type here is derived from `api-schema.d.ts`, generated from the committed `openapi.json`
 * (`npm run api:types`). Nothing redeclares an API shape by hand: a rename in the API becomes a
 * compile error here instead of an `undefined` at runtime.
 */
export type Schemas = components['schemas']

export type Timesheet = Schemas['TimesheetModel']
export type TimesheetListItem = Schemas['TimesheetListModel']
export type Attestation = Schemas['AttestationModel']
export type SubmitTimesheet = Schemas['SubmitTimesheetModel']
export type ApproveTimesheet = Schemas['ApproveTimesheetModel']
export type ShiftEntry = Schemas['ShiftEntryModel']
export type SaveShiftEntry = Schemas['SaveShiftEntryModel']
export type SaveShiftEntries = Schemas['SaveShiftEntriesModel']
export type BulkShiftEntryResult = Schemas['BulkShiftEntryResultModel']
export type CopyPreviousResult = Schemas['CopyPreviousResultModel']
export type ShiftTemplate = Schemas['ShiftTemplateModel']
export type SaveShiftTemplate = Schemas['SaveShiftTemplateModel']
export type ShiftDefaults = Schemas['ShiftDefaultsModel']
export type ClockStatus = Schemas['ClockStatusModel']
export type ClockPunch = Schemas['ClockPunchModel']
export type SaveClockPunch = Schemas['SaveClockPunchModel']
export type ClockPunchKind = Schemas['ClockPunchKindConstants']
export type TimesheetDocument = Schemas['TimesheetDocumentModel']
export type SuggestedShift = Schemas['SuggestedShiftModel']
export type Expense = Schemas['ExpenseModel']
export type SaveExpense = Schemas['SaveExpenseModel']
export type RequestExpenseCorrection = Schemas['RequestExpenseCorrectionModel']
export type MileageQuote = Schemas['MileageQuoteModel']
export type MileageRate = Schemas['MileageRateModel']
export type SaveMileageRate = Schemas['SaveMileageRateModel']
export type MileageRateScope = Schemas['MileageRateScopeConstants']
export type ExpenseRules = Schemas['ExpenseRulesModel']
export type SaveExpenseRules = Schemas['SaveExpenseRulesModel']
export type ExpensePolicy = Schemas['ExpensePolicyModel']
export type TimesheetPay = Schemas['TimesheetPayModel']
export type TimesheetFlag = Schemas['TimesheetFlagModel']
export type ApprovalEvent = Schemas['ApprovalEventModel']
export type Assignment = Schemas['AssignmentModel']
export type RateCard = Schemas['RateCardModel']
export type GsaLimit = Schemas['GsaLimitModel']
export type StipendUnit = Schemas['StipendUnitConstants']
export type SaveAssignment = Schemas['SaveAssignmentModel']
export type OvertimeRule = Schemas['OvertimeRuleModel']
export type OvertimeRuleName = Schemas['OvertimeRuleConstants']
export type OvertimeDefault = Schemas['OvertimeDefaultModel']
export type AssignmentRuleChange = Schemas['AssignmentRuleChangeModel']
export type SaveRateCard = Schemas['SaveRateCardModel']
export type Facility = Schemas['FacilityModel']
export type SaveFacility = Schemas['SaveFacilityModel']
export type FacilityApprover = Schemas['FacilityApproverModel']
export type Delegation = Schemas['DelegationModel']
export type CreateDelegation = Schemas['CreateDelegationModel']
export type DelegateCandidate = Schemas['DelegateCandidateModel']
export type ApproveManyResult = Schemas['ApproveManyResultModel']
export type Invoice = Schemas['InvoiceModel']
export type InvoiceLineSource = Schemas['InvoiceLineSourceModel']
export type AuditEntry = Schemas['AuditEntryModel']
export type AuditChange = Schemas['AuditChangeModel']
export type MessageSample = Schemas['MessageSampleModel']
export type FacilityPortal = Schemas['FacilityPortalModel']
export type PortalInvoice = Schemas['PortalInvoiceModel']
export type PortalClinician = Schemas['PortalClinicianModel']
export type PortalWeek = Schemas['PortalWeekSpendModel']
export type PortalUnit = Schemas['PortalUnitSpendModel']
export type PortalWeekPage = Schemas['PortalWeekSpendModelPaginatedResponseModel']
export type PortalUnitPage = Schemas['PortalUnitSpendModelPaginatedResponseModel']
export type PortalInvoicePage = Schemas['PortalInvoiceModelPaginatedResponseModel']
export type PortalClinicianPage = Schemas['PortalClinicianModelPaginatedResponseModel']
export type Earnings = Schemas['EarningsModel']
export type EarningsWeek = Schemas['EarningsWeekModel']
export type EarningsRate = Schemas['EarningsRateModel']
export type PayFrequency = Schemas['PayFrequencyConstants']
export type Digest = Schemas['DigestModel']
export type DigestLine = Schemas['DigestLineModel']
export type DigestMargin = Schemas['DigestMarginModel']
export type AuditPage = Schemas['AuditEntryModelPaginatedResponseModel']
export type AuditEntityKind = Schemas['AuditEntityKindConstants']
export type AuditSource = Schemas['AuditSourceConstants']
export type InvoiceListItem = Schemas['InvoiceListModel']
export type InvoicePayment = Schemas['InvoicePaymentModel']
export type SaveInvoicePayment = Schemas['SaveInvoicePaymentModel']
export type PaymentMethod = Schemas['InvoicePaymentMethodConstants']
export type AccountingFormat = Schemas['AccountingExportFormatConstants']
export type FacilityBilling = Schemas['FacilityBillingModel']
export type SaveFacilityBilling = Schemas['SaveFacilityBillingModel']
export type PayrollBatch = Schemas['PayrollBatchModel']
export type PayrollLayout = Schemas['PayrollLayoutModel']
export type PayrollExportPreview = Schemas['PayrollExportPreviewModel']
export type PayrollExportSetting = Schemas['PayrollExportSettingModel']
export type SavePayrollExportSetting = Schemas['SavePayrollExportSettingModel']
export type SaveClinician = Schemas['SaveClinicianModel']
export type PayrollBatchListItem = Schemas['PayrollBatchListModel']
export type ReportSummary = Schemas['ReportSummaryModel']
export type ReportWeek = Schemas['ReportWeekModel']
export type ReportFacility = Schemas['ReportFacilityModel']
export type ReportAttention = Schemas['ReportAttentionModel']
export type ReportMarginRow = Schemas['ReportMarginRowModel']
export type ReportCashBucket = Schemas['ReportCashBucketModel']
export type ReportRiskStage = Schemas['ReportRiskStageModel']
export type ReportRiskStageName = Schemas['ReportRiskStageConstants']
export type ReportCycleStep = Schemas['ReportCycleStepModel']
export type ReportCycleStepName = Schemas['ReportCycleStepConstants']
export type ReportOvertimeRow = Schemas['ReportOvertimeRowModel']
export type ReportOvertimeLeak = Schemas['ReportOvertimeLeakConstants']
export type ReportRunwayItem = Schemas['ReportRunwayItemModel']
export type ReportExpiringCredential = Schemas['ReportExpiringCredentialModel']
export type ReportFlagCount = Schemas['ReportFlagCountModel']
export type AccountManager = Schemas['AssignmentAccountManagerModel']
export type CurrentUser = Schemas['CurrentUserModel']
export type TokenResult = Schemas['TokenResultModel']

export type TimesheetStatus = Schemas['TimesheetStatusConstants']
export type InvoiceStatus = Schemas['InvoiceStatusConstants']
export type PayrollBatchStatus = Schemas['PayrollBatchStatusConstants']
export type AssignmentStatus = Schemas['AssignmentStatusConstants']
export type CorrectionStatus = Schemas['CorrectionStatusConstants']
export type ShiftType = Schemas['ShiftTypeConstants']
export type RateType = Schemas['RateTypeConstants']
export type ExpenseType = Schemas['ExpenseTypeConstants']
export type Permission = Schemas['PermissionConstants']

export type User = Schemas['UserModel']
export type CreateUser = Schemas['CreateUserModel']
export type UpdateUser = Schemas['UpdateUserModel']
export type UserRole = Schemas['UserRoleConstants']
export type UserStatus = Schemas['UserStatusConstants']
export type AccountTokenInfo = Schemas['AccountTokenInfoModel']
export type Message = Schemas['MessageModel']
export type MessageDetail = Schemas['MessageDetailModel']
export type NotificationSettings = Schemas['NotificationSettingsModel']
export type NotificationPreference = Schemas['NotificationPreferenceModel']
export type UpdateNotificationSettings = Schemas['UpdateNotificationSettingsModel']
export type NotificationChannel = Schemas['NotificationChannelConstants']
export type NotificationKind = Schemas['NotificationKindConstants']
export type DeliveryStatus = Schemas['NotificationDeliveryStatusConstants']

type Query<P extends keyof paths> = paths[P] extends { get: { parameters: { query?: infer Q } } }
  ? NonNullable<Q>
  : never
/** The paging half of a list request. The API defaults to page 1 of 25 and refuses more than 100 a page. */
type Paging = {
  PageNumber?: number
  PageSize?: number
  Order?: string
  Search?: string
}
type Listing<P extends keyof paths> = Omit<Query<P>, keyof Paging> & Paging

export type TimesheetFilter = Listing<'/api/v1/timesheet'>
export type TimesheetBoardFilter = Listing<'/api/v1/timesheet/board'>
export type InvoiceFilter = Listing<'/api/v1/invoice'>
export type AssignmentFilter = Listing<'/api/v1/assignment'>
export type PayrollBatchLineFilter = Listing<'/api/v1/payroll-batch/{payrollBatchId}/line'>
export type ExpiringCredentialFilter = Listing<'/api/v1/credential/expiring'>
export type MessageFilter = Listing<'/api/v1/message'>
export type PayrollBatchFilter = Listing<'/api/v1/payroll-batch'>
export type UserFilter = Listing<'/api/v1/user'>
export type AuditFilter = Listing<'/api/v1/audit'>
export type PortalListFilter = Listing<'/api/v1/facility-portal/weeks'>

export type TimesheetPage = Schemas['TimesheetListModelPaginatedResponseModel']
export type InvoicePage = Schemas['InvoiceListModelPaginatedResponseModel']
export type MessagePage = Schemas['MessageModelPaginatedResponseModel']
export type PayrollBatchPage = Schemas['PayrollBatchListModelPaginatedResponseModel']
export type PayrollBatchLinePage = Schemas['PayrollBatchLineModelPaginatedResponseModel']
/**
 * A paged endpoint must answer with a page. An older API still answers with a bare list, which would
 * otherwise crash the screen to a blank page; say what is wrong instead.
 */
function expectPage<T extends { items: unknown[] }>(body: T): T {
  if (!body || !Array.isArray(body.items))
    throw new Error(
      'The server sent an unexpected response. The API may need to be updated and restarted.',
    )
  return body
}

export type AssignmentPage = Schemas['AssignmentModelPaginatedResponseModel']
export type CredentialPage = Schemas['CredentialModelPaginatedResponseModel']
export type UserPage = Schemas['UserModelPaginatedResponseModel']
export type TimesheetBoard = Schemas['TimesheetBoardModel']
export type TimesheetBoardColumn = Schemas['TimesheetBoardColumnModel']

const BASE = (import.meta.env?.VITE_API_URL as string | undefined) ?? '/api/v1'

export class ApiError extends Error {
  readonly status: number
  /** Field-by-field messages from a 422, keyed the way the server names them (`Add[1].Start`). */
  readonly errors: Record<string, string[]>

  constructor(status: number, message: string, errors: Record<string, string[]> = {}) {
    super(message)
    this.status = status
    this.errors = errors
  }
}

/**
 * Fired when a request that carried a bearer token comes back 401 (a 403 only means this role may not do that). `AuthProvider` is the one
 * listener: it clears the session and redirects to sign-in (standards.md §26). A wrong password on the
 * sign-in form carries no token, so it never triggers this, and neither does the public approval link.
 */
export const UNAUTHORIZED_EVENT = 'timesheets:unauthorized'

let tokenSource: () => string | null = () => null

/** The auth provider registers where the current bearer token lives. */
export function setTokenSource(source: () => string | null) {
  tokenSource = source
}

async function dispatch(path: string, init: RequestInit): Promise<Response> {
  const token = tokenSource()
  const headers = new Headers(init.headers)
  if (token) headers.set('Authorization', `Bearer ${token}`)
  const res = await fetch(`${BASE}${path}`, { ...init, headers })
  if (!res.ok) {
    if (token && (res.status === 401 || res.status === 403)) notifyUnauthorized(res.status)
    let message = `Request to ${path} failed with status ${res.status}`
    let errors: Record<string, string[]> = {}
    try {
      const body = (await res.json()) as {
        detail?: string
        title?: string
        errors?: Record<string, string[]>
      }
      message = body.detail ?? body.title ?? message
      errors = body.errors ?? {}
      // Never show a .NET exception's default text; the first field message says what to fix.
      if (/^Exception of type /.test(message))
        message = Object.values(errors)[0]?.[0] ?? body.title ?? message
    } catch {
      // not JSON; keep the status-based message
    }
    throw new ApiError(res.status, message, errors)
  }
  return res
}

/** A 401 means the token is dead. A 403 means this role may not do that, which is not a reason to sign out. */
function notifyUnauthorized(status: number) {
  if (status === 401 && typeof window !== 'undefined')
    window.dispatchEvent(new Event(UNAUTHORIZED_EVENT))
}

async function json<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers)
  if (init.body !== undefined && !(init.body instanceof FormData))
    headers.set('Content-Type', 'application/json')
  const res = await dispatch(path, { ...init, headers })
  if (res.status === 204) return undefined as T
  const text = await res.text()
  return (text ? JSON.parse(text) : undefined) as T
}

async function blob(path: string): Promise<Blob> {
  return (await dispatch(path, {})).blob()
}

function qs(params?: Record<string, string | number | boolean | undefined | null>): string {
  if (!params) return ''
  const search = new URLSearchParams()
  for (const [k, v] of Object.entries(params))
    if (v !== undefined && v !== null && v !== '') search.set(k, String(v))
  const text = search.toString()
  return text ? `?${text}` : ''
}

const post = <T>(path: string, body?: unknown) =>
  json<T>(path, { method: 'POST', body: JSON.stringify(body ?? {}) })
const put = <T>(path: string, body: unknown) =>
  json<T>(path, { method: 'PUT', body: JSON.stringify(body) })
const del = (path: string) => json<void>(path, { method: 'DELETE' })

// ---- auth -----------------------------------------------------------------------------------------------
export const login = (body: Schemas['LoginModel']) => post<TokenResult>('/auth/login', body)
export const fetchMe = () => json<CurrentUser>('/auth/me')
export const updateProfile = (displayName: string) =>
  put<CurrentUser>('/auth/profile', { displayName })
/** Ends every other session and returns a token for this one. */
export const changePassword = (currentPassword: string, newPassword: string) =>
  put<TokenResult>('/auth/password', { currentPassword, newPassword })

// ---- invitations, password reset and sign-in links (no bearer token) ---------------------------------------
const enc = encodeURIComponent
export const requestPasswordReset = (email: string) => post<void>('/auth/password-reset', { email })
export const fetchPasswordResetInfo = (token: string) =>
  json<AccountTokenInfo>(`/auth/password-reset/${enc(token)}`)
export const resetPassword = (token: string, newPassword: string) =>
  post<TokenResult>(`/auth/password-reset/${enc(token)}`, { newPassword })
export const fetchInviteInfo = (token: string) =>
  json<AccountTokenInfo>(`/auth/invite/${enc(token)}`)
export const acceptInvite = (token: string, password: string) =>
  post<TokenResult>(`/auth/invite/${enc(token)}`, { password })
export const requestSignInLink = (email: string) => post<void>('/auth/sign-in-link', { email })
export const redeemSignInLink = (token: string) =>
  post<TokenResult>(`/auth/sign-in-link/${enc(token)}`)

// ---- user administration ------------------------------------------------------------------------------------
export const fetchUsers = (filter?: UserFilter) => json<UserPage>(`/user${qs(filter)}`)
export const createUser = (body: CreateUser) => post<User>('/user', body)
export const updateUser = (id: string, body: UpdateUser) => put<User>(`/user/${id}`, body)
export const resendInvite = (id: string) => post<User>(`/user/${id}/invite`)
export const revokeInvite = (id: string) => json<User>(`/user/${id}/invite`, { method: 'DELETE' })
export const sendUserPasswordReset = (id: string) => post<User>(`/user/${id}/password-reset`)
export const unlockUser = (id: string) => post<User>(`/user/${id}/unlock`)
export const addFacilityApprover = (facilityId: string, appUserId: string, isBackup = false) =>
  post<unknown>(`/facility/${facilityId}/approver`, { appUserId, isBackup })
export const fetchFacilityApprovers = (facilityId: string) =>
  json<FacilityApprover[]>(`/facility/${facilityId}/approver`)
export const saveFacility = (facilityId: string, body: SaveFacility) =>
  put<Facility>(`/facility/${facilityId}`, body)
export const removeFacilityApprover = (facilityId: string, appUserId: string) =>
  del(`/facility/${facilityId}/approver/${appUserId}`)

// ---- reports ----------------------------------------------------------------------------------------------
export const fetchReportSummary = (weeks: number) =>
  json<ReportSummary>(`/report/summary${qs({ weeks })}`)

// ---- reference data ---------------------------------------------------------------------------------------
export const fetchFacilities = () => json<Facility[]>('/facility')
export const fetchAssignments = (filter?: AssignmentFilter) =>
  json<AssignmentPage>(`/assignment${qs(filter)}`).then(expectPage)
export const fetchAssignment = (id: string) => json<Assignment>(`/assignment/${id}`)
export const fetchAccountManagers = () => json<AccountManager[]>('/assignment/account-managers')
export const updateAssignment = (id: string, body: SaveAssignment) =>
  put<Assignment>(`/assignment/${id}`, body)
export const fetchOvertimeHistory = (id: string) =>
  json<AssignmentRuleChange[]>(`/assignment/${id}/overtime-history`)
export const fetchOvertimeRules = () => json<OvertimeRule[]>('/overtime-rule')
export const fetchOvertimeDefault = (state?: string | null) =>
  json<OvertimeDefault>(`/overtime-rule/default${qs({ state })}`)
export const fetchGsaLimit = (assignmentId: string, date: string) =>
  json<GsaLimit>(`/gsa-per-diem${qs({ assignmentId, date })}`)
export const fetchRateCards = (assignmentId: string) =>
  json<RateCard[]>(`/assignment/${assignmentId}/rate-card`)
export const createRateCard = (assignmentId: string, body: SaveRateCard) =>
  post<RateCard>(`/assignment/${assignmentId}/rate-card`, body)
export const updateRateCard = (assignmentId: string, rateCardId: string, body: SaveRateCard) =>
  put<RateCard>(`/assignment/${assignmentId}/rate-card/${rateCardId}`, body)
export const deleteRateCard = (assignmentId: string, rateCardId: string) =>
  del(`/assignment/${assignmentId}/rate-card/${rateCardId}`)

// ---- timesheets -----------------------------------------------------------------------------------------------
export const fetchTimesheets = (filter?: TimesheetFilter) =>
  json<TimesheetPage>(`/timesheet${qs(filter)}`)
export const fetchTimesheetBoard = (filter?: TimesheetBoardFilter) =>
  json<TimesheetBoard>(`/timesheet/board${qs(filter)}`)
export const fetchTimesheet = (id: string) => json<Timesheet>(`/timesheet/${id}`)
export const openTimesheet = (assignmentId: string, date: string) =>
  post<Timesheet>('/timesheet', { assignmentId, date })
export const submitTimesheet = (id: string, body: SubmitTimesheet) =>
  post<Timesheet>(`/timesheet/${id}/submit`, body)
export const fetchAttestations = (id: string) => json<Attestation[]>(`/timesheet/${id}/attestation`)
export const fetchTimesheetBackupPdf = (id: string) => blob(`/timesheet/${id}/pdf`)
export const fetchInvoiceBackupPdf = (id: string) => blob(`/invoice/${id}/backup-pdf`)
export const fetchTimesheetPay = (id: string) => json<TimesheetPay>(`/timesheet/${id}/pay`)
export const addEntry = (id: string, body: SaveShiftEntry) =>
  post<ShiftEntry>(`/timesheet/${id}/entry`, body)
export const updateEntry = (id: string, entryId: string, body: SaveShiftEntry) =>
  put<ShiftEntry>(`/timesheet/${id}/entry/${entryId}`, body)
export const deleteEntry = (id: string, entryId: string) => del(`/timesheet/${id}/entry/${entryId}`)
export const bulkEntries = (id: string, body: SaveShiftEntries) =>
  post<BulkShiftEntryResult>(`/timesheet/${id}/entries/bulk`, body)
export const copyPreviousWeek = (id: string) =>
  post<CopyPreviousResult>(`/timesheet/${id}/copy-previous`)

export const fetchShiftTemplates = (assignmentId: string) =>
  json<ShiftTemplate[]>(`/assignment/${assignmentId}/shift-template`)
export const createShiftTemplate = (assignmentId: string, body: SaveShiftTemplate) =>
  post<ShiftTemplate>(`/assignment/${assignmentId}/shift-template`, body)
export const updateShiftTemplate = (assignmentId: string, id: string, body: SaveShiftTemplate) =>
  put<ShiftTemplate>(`/assignment/${assignmentId}/shift-template/${id}`, body)
export const deleteShiftTemplate = (assignmentId: string, id: string) =>
  del(`/assignment/${assignmentId}/shift-template/${id}`)

export const fetchClock = () => json<ClockStatus>('/clock')
export const punchClock = (body: SaveClockPunch) => post<ClockStatus>('/clock/punch', body)
export const discardClock = () => json<ClockStatus>('/clock', { method: 'DELETE' })
export const fetchTimesheetPunches = (id: string) => json<ClockPunch[]>(`/clock/timesheet/${id}`)
export const fetchTimesheetDocuments = (id: string) =>
  json<TimesheetDocument[]>(`/timesheet/${id}/document`)
export const uploadTimesheetDocument = (id: string, file: File) => {
  const form = new FormData()
  form.append('file', file)
  return json<TimesheetDocument>(`/timesheet/${id}/document`, { method: 'POST', body: form })
}
export const fetchTimesheetDocumentFile = (id: string, documentId: string) =>
  blob(`/timesheet/${id}/document/${documentId}`)
export const deleteTimesheetDocument = (id: string, documentId: string) =>
  del(`/timesheet/${id}/document/${documentId}`)
export const fetchExpenses = (id: string) => json<Expense[]>(`/timesheet/${id}/expense`)
export const addExpense = (id: string, body: SaveExpense) =>
  post<Expense>(`/timesheet/${id}/expense`, body)
export const deleteExpense = (id: string, expenseId: string) =>
  del(`/timesheet/${id}/expense/${expenseId}`)
export const uploadReceipt = (id: string, expenseId: string, file: File) => {
  const form = new FormData()
  form.append('file', file)
  return json<Expense>(`/timesheet/${id}/expense/${expenseId}/receipt`, {
    method: 'POST',
    body: form,
  })
}
export const fetchReceipt = (id: string, expenseId: string, receiptId: string) =>
  blob(`/timesheet/${id}/expense/${expenseId}/receipt/${receiptId}`)
export const fetchMileageQuote = (id: string, date: string) =>
  json<MileageQuote>(`/timesheet/${id}/expense/mileage-quote/${date}`)
export const deleteReceipt = (id: string, expenseId: string, receiptId: string) =>
  del(`/timesheet/${id}/expense/${expenseId}/receipt/${receiptId}`)

export const requestExpenseCorrection = (
  id: string,
  expenseId: string,
  body: RequestExpenseCorrection,
) => post<Expense>(`/timesheet/${id}/expense-correction/${expenseId}`, body)
export const requestExpenseVoid = (id: string, expenseId: string, reason: string) =>
  post<Expense>(`/timesheet/${id}/expense-correction/${expenseId}/void`, { reason })
export const withdrawExpenseCorrection = (id: string, correctionId: string) =>
  del(`/timesheet/${id}/expense-correction/${correctionId}`)
export const approveExpenseCorrection = (id: string, correctionId: string) =>
  post<void>(`/timesheet/${id}/expense-correction/${correctionId}/approve`)
export const rejectExpenseCorrection = (id: string, correctionId: string, reason: string) =>
  post<void>(`/timesheet/${id}/expense-correction/${correctionId}/reject`, { reason })

export const fetchMileageRates = () => json<MileageRate[]>('/mileage-rate')
export const createMileageRate = (body: SaveMileageRate) => post<MileageRate>('/mileage-rate', body)
export const deleteMileageRate = (id: string) => del(`/mileage-rate/${id}`)
export const fetchExpenseRules = (facilityId: string) =>
  json<ExpenseRules>(`/facility/${facilityId}/expense-rule`)
export const saveExpenseRules = (facilityId: string, body: SaveExpenseRules) =>
  put<ExpenseRules>(`/facility/${facilityId}/expense-rule`, body)

export const fetchFlags = (id: string) => json<TimesheetFlag[]>(`/timesheet/${id}/flag`)
export const acknowledgeFlag = (id: string, flagId: string, note?: string) =>
  post<TimesheetFlag>(`/timesheet/${id}/flag/${flagId}/acknowledge`, { note: note?.trim() || null })
export const fetchApprovalEvents = (id: string) =>
  json<ApprovalEvent[]>(`/timesheet/${id}/approval/event`)
export const approveTimesheet = (id: string, body: ApproveTimesheet = {}) =>
  post<Timesheet>(`/timesheet/${id}/approval/approve`, body)
export const rejectTimesheet = (id: string, reason: string) =>
  post<Timesheet>(`/timesheet/${id}/approval/reject`, { reason })
export const approveMany = (timesheetIds: string[], fullName?: string) =>
  post<ApproveManyResult>('/approval/approve-many', {
    timesheetIds,
    fullName: fullName?.trim() || null,
  })
export const fetchDelegations = () => json<Delegation[]>('/delegation')
export const fetchDelegateCandidates = () => json<DelegateCandidate[]>('/delegation/candidate')
export const createDelegation = (body: CreateDelegation) => post<Delegation>('/delegation', body)
export const deleteDelegation = (id: string) => del(`/delegation/${id}`)
export const remindApprover = (id: string) => post<Timesheet>(`/timesheet/${id}/approval/remind`)

export const requestCorrection = (id: string, body: Schemas['RequestCorrectionModel']) =>
  post<ShiftEntry>(`/timesheet/${id}/correction`, body)
export const requestVoid = (id: string, adjustsEntryId: string, reason: string) =>
  post<ShiftEntry>(`/timesheet/${id}/correction/void`, { adjustsEntryId, reason })
export const withdrawCorrection = (id: string, entryId: string) =>
  del(`/timesheet/${id}/correction/${entryId}`)
export const approveCorrection = (id: string, entryId: string) =>
  post<void>(`/timesheet/${id}/correction/${entryId}/approve`)
export const rejectCorrection = (id: string, entryId: string, reason: string) =>
  post<void>(`/timesheet/${id}/correction/${entryId}/reject`, { reason })

// ---- messages and notification settings --------------------------------------------------------------------------
export const fetchMessages = (filter?: MessageFilter) => json<MessagePage>(`/message${qs(filter)}`)
export const fetchMessage = (id: string) => json<MessageDetail>(`/message/${id}`)
export const fetchUnreadCount = () =>
  json<Schemas['UnreadMessageCountModel']>('/message/unread-count')
export const markMessageRead = (id: string) => put<Message>(`/message/${id}/read`, {})
export const fetchTimesheetMessages = (id: string) => json<Message[]>(`/timesheet/${id}/message`)
export const fetchMessageSamples = () => json<MessageSample[]>('/message-sample')
export const fetchEarnings = () => json<Earnings>('/earnings')
export const fetchFacilityPortal = (facilityId?: string) =>
  json<FacilityPortal>(`/facility-portal${qs({ facilityId })}`)
export const fetchPortalWeeks = (filter: PortalListFilter) =>
  json<PortalWeekPage>(`/facility-portal/weeks${qs(filter)}`).then(expectPage)
export const fetchPortalUnits = (filter: PortalListFilter) =>
  json<PortalUnitPage>(`/facility-portal/units${qs(filter)}`).then(expectPage)
export const fetchPortalOpenInvoices = (filter: PortalListFilter) =>
  json<PortalInvoicePage>(`/facility-portal/open-invoices${qs(filter)}`).then(expectPage)
export const fetchPortalPaidInvoices = (filter: PortalListFilter) =>
  json<PortalInvoicePage>(`/facility-portal/paid-invoices${qs(filter)}`).then(expectPage)
export const fetchPortalClinicians = (filter: PortalListFilter) =>
  json<PortalClinicianPage>(`/facility-portal/clinicians${qs(filter)}`).then(expectPage)
export const fetchDigest = () => json<Digest>('/digest')
export const sendDigest = () => post<Digest>('/digest/send')
export const fetchNotificationSettings = () => json<NotificationSettings>('/notification-settings')
export const saveNotificationSettings = (body: UpdateNotificationSettings) =>
  put<NotificationSettings>('/notification-settings', body)

// ---- the private approval link (no bearer token) -----------------------------------------------------------------
export const fetchLinkTimesheet = (token: string) =>
  json<Timesheet>(`/approval-link/${encodeURIComponent(token)}`)
export const approveByLink = (token: string, body: ApproveTimesheet = {}) =>
  post<Timesheet>(`/approval-link/${encodeURIComponent(token)}/approve`, body)
export const rejectByLink = (token: string, reason: string) =>
  post<Timesheet>(`/approval-link/${encodeURIComponent(token)}/reject`, { reason })

// ---- invoices -----------------------------------------------------------------------------------------------------
export const fetchInvoices = (filter?: InvoiceFilter) => json<InvoicePage>(`/invoice${qs(filter)}`)
export const fetchInvoice = (id: string) => json<Invoice>(`/invoice/${id}`)
export const fetchInvoiceLineSource = (invoiceId: string, lineId: string) =>
  json<InvoiceLineSource>(`/invoice/${invoiceId}/line/${lineId}/source`)
export const fetchAudit = (filter?: AuditFilter) => json<AuditPage>(`/audit${qs(filter)}`)
export const fetchAuditCsv = (filter?: AuditFilter) => blob(`/audit/export${qs(filter)}`)
export const createInvoiceDraft = (body: Schemas['CreateInvoiceDraftModel']) =>
  post<Invoice>('/invoice', body)
export const rebuildInvoice = (id: string) => post<Invoice>(`/invoice/${id}/rebuild`)
export const deleteInvoiceDraft = (id: string) => del(`/invoice/${id}`)
export const issueInvoice = (a: { id: string; emailToBilling: boolean }) =>
  post<Invoice>(`/invoice/${a.id}/issue`, { emailToBilling: a.emailToBilling })
export const sendInvoice = (id: string) => post<Invoice>(`/invoice/${id}/send`)
export const voidInvoice = (id: string, reason: string) =>
  post<Invoice>(`/invoice/${id}/void`, { reason })
export const recordInvoicePayment = (a: { id: string; body: SaveInvoicePayment }) =>
  post<Invoice>(`/invoice/${a.id}/payment`, a.body)
export const deleteInvoicePayment = (a: { id: string; paymentId: string }) =>
  json<Invoice>(`/invoice/${a.id}/payment/${a.paymentId}`, { method: 'DELETE' })
export const fetchAccountingExport = (q: { from: string; to: string; format: AccountingFormat }) =>
  blob(`/invoice/accounting-export${qs(q)}`)
export const fetchFacilityBilling = (facilityId: string) =>
  json<FacilityBilling>(`/facility/${facilityId}/billing`)
export const saveFacilityBilling = (a: { facilityId: string; body: SaveFacilityBilling }) =>
  put<FacilityBilling>(`/facility/${a.facilityId}/billing`, a.body)
export const fetchInvoicePdf = (id: string) => blob(`/invoice/${id}/pdf`)

// ---- payroll -----------------------------------------------------------------------------------------------------
export const fetchPayrollBatches = (filter?: PayrollBatchFilter) =>
  json<PayrollBatchPage>(`/payroll-batch${qs(filter)}`)
export const fetchPayrollBatch = (id: string) => json<PayrollBatch>(`/payroll-batch/${id}`)
export const fetchPayrollBatchLines = (id: string, filter?: PayrollBatchLineFilter) =>
  json<PayrollBatchLinePage>(`/payroll-batch/${id}/line${qs(filter)}`)
export const createPayrollBatch = (body: Schemas['CreatePayrollBatchModel']) =>
  post<PayrollBatch>('/payroll-batch', body)
export const rebuildPayrollBatch = (id: string) =>
  post<PayrollBatch>(`/payroll-batch/${id}/rebuild`)
export const deletePayrollBatch = (id: string) => del(`/payroll-batch/${id}`)
export const exportPayrollBatch = (id: string, layout?: string) =>
  post<PayrollBatch>(`/payroll-batch/${id}/export${qs({ layout })}`)
export const fetchPayrollCsv = (id: string, layout?: string) =>
  blob(`/payroll-batch/${id}/csv${qs({ layout })}`)
export const fetchPayrollLayouts = () => json<PayrollLayout[]>('/payroll-batch/layout')
export const fetchPayrollPreview = (id: string, layout: string) =>
  json<PayrollExportPreview>(`/payroll-batch/${id}/preview${qs({ layout })}`)
export const fetchPayrollExportSetting = () => json<PayrollExportSetting>('/payroll-export-setting')
export const savePayrollExportSetting = (body: SavePayrollExportSetting) =>
  put<PayrollExportSetting>('/payroll-export-setting', body)

// ---- credentials ---------------------------------------------------------------------------------------------
export type Clinician = Schemas['ClinicianModel']
export type CredentialType = Schemas['CredentialTypeModel']
export type SaveCredentialType = Schemas['SaveCredentialTypeModel']
export type Credential = Schemas['CredentialModel']
export type SaveCredential = Schemas['SaveCredentialModel']
export type CredentialRequirements = Schemas['CredentialRequirementsModel']
export type SaveCredentialRequirements = Schemas['SaveCredentialRequirementsModel']
export type CredentialIssue = Schemas['CredentialIssueModel']
export type CredentialGate = Schemas['CredentialGateConstants']

export const fetchClinicians = () => json<Clinician[]>('/clinician')
export const updateClinician = (id: string, body: SaveClinician) =>
  put<Clinician>(`/clinician/${id}`, body)
export const fetchCredentialTypes = () => json<CredentialType[]>('/credential/type')
export const createCredentialType = (body: SaveCredentialType) =>
  post<CredentialType>('/credential/type', body)
export const updateCredentialType = (id: string, body: SaveCredentialType) =>
  put<CredentialType>(`/credential/type/${id}`, body)
export const fetchClinicianCredentials = (clinicianId: string) =>
  json<Credential[]>(`/credential/clinician/${clinicianId}`)
export const addCredential = (clinicianId: string, body: SaveCredential) =>
  post<Credential>(`/credential/clinician/${clinicianId}`, body)
export const updateCredential = (id: string, body: SaveCredential) =>
  put<Credential>(`/credential/${id}`, body)
export const deleteCredential = (id: string) => del(`/credential/${id}`)
export const verifyCredential = (id: string) => post<Credential>(`/credential/${id}/verify`)
export const uploadCredentialDocument = (id: string, file: File) => {
  const form = new FormData()
  form.append('file', file)
  return json<Credential>(`/credential/${id}/document`, { method: 'POST', body: form })
}
export const fetchCredentialDocument = (id: string) => blob(`/credential/${id}/document`)
export const fetchExpiringCredentials = (filter?: ExpiringCredentialFilter) =>
  json<CredentialPage>(`/credential/expiring${qs(filter)}`).then(expectPage)
export const fetchFacilityRequirements = (facilityId: string) =>
  json<CredentialRequirements>(`/credential/requirement/facility/${facilityId}`)
export const saveFacilityRequirements = (facilityId: string, body: SaveCredentialRequirements) =>
  put<CredentialRequirements>(`/credential/requirement/facility/${facilityId}`, body)
export const fetchAssignmentRequirements = (assignmentId: string) =>
  json<CredentialRequirements>(`/credential/requirement/assignment/${assignmentId}`)
export const saveAssignmentRequirements = (
  assignmentId: string,
  body: SaveCredentialRequirements,
) => put<CredentialRequirements>(`/credential/requirement/assignment/${assignmentId}`, body)
export const overrideCredentialGate = (timesheetId: string, reason: string) =>
  post<CredentialIssue[]>(`/credential/override/${timesheetId}`, { reason })
