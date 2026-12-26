import { useState } from 'react'
import { Link, useParams, useSearchParams } from 'react-router-dom'
import { useAuth } from '../auth/auth'
import {
  useAddEntry,
  useApprovalEvents,
  useAttestations,
  useDownloadTimesheetBackup,
  useApproveCorrection,
  useApproveTimesheet,
  useDeleteEntry,
  useRejectCorrection,
  useRejectTimesheet,
  useRequestCorrection,
  useRequestVoid,
  useSubmitTimesheet,
  useTimesheet,
  useTimesheetMessages,
  useTimesheetDocuments,
  useTimesheetPunches,
  useTimesheetPay,
  useUpdateEntry,
  useWithdrawCorrection,
} from '../lib/queries'
import type { ApiError, ShiftEntry, Timesheet } from '../lib/api'
import { locationLabel, punchKindLabel } from '../lib/clock'
import { expenseIdFromErrors, expenseRowId } from '../lib/expenses'
import {
  formatDateTime,
  formatHours,
  formatUnits,
  formatMoney,
  formatWeek,
  formatUtc,
  humanize,
  zoneAbbreviation,
} from '../lib/format'
import { deliverySummary, kindLabel } from '../lib/messages'
import { AuditPanel } from '../components/AuditTrail'
import { FlagReview } from '../components/FlagReview'
import { StatusBadge } from '../components/StatusBadge'
import {
  Button,
  Card,
  ConfirmDialog,
  EmptyState,
  ErrorState,
  Field,
  FormDialog,
} from '../components/ui'
import { saveBlob } from '../lib/download'
import { SkeletonDetail, SkeletonRows } from '../components/Skeletons'
import { EntriesHeader, EntryRow } from '../components/Entries'
import { ShiftForm } from '../components/ShiftForm'
import { ScanCard, ScanViewer } from '../components/ScanCard'
import { WeekGrid } from '../components/WeekGrid'
import { useToast } from '../components/toastContext'
import { CredentialNotice } from '../components/CredentialNotice'
import { ExpenseSection } from '../components/ExpenseSection'
import { CLINICIAN_STATEMENT, SignDialog } from '../components/SignDialog'

type Mode =
  | { kind: 'none' }
  | { kind: 'add' }
  | { kind: 'edit'; entry: ShiftEntry }
  | { kind: 'correct'; entry: ShiftEntry }
  | { kind: 'addLate' }

export default function TimesheetPage() {
  const { id = '' } = useParams()
  const sheet = useTimesheet(id)
  if (sheet.isPending) return <SkeletonDetail label="Loading timesheet..." />
  if (sheet.isError) return <ErrorState error={sheet.error} retry={() => void sheet.refetch()} />
  return <TimesheetView sheet={sheet.data} />
}

function TimesheetView({ sheet }: { sheet: Timesheet }) {
  const { can } = useAuth()
  const id = sheet.timesheetId
  const [mode, setMode] = useState<Mode>({ kind: 'none' })
  const [confirmDelete, setConfirmDelete] = useState<ShiftEntry | null>(null)
  const [confirmVoid, setConfirmVoid] = useState<ShiftEntry | null>(null)
  const [voidReason, setVoidReason] = useState('')
  const [confirmSubmit, setConfirmSubmit] = useState(false)
  const [confirmApprove, setConfirmApprove] = useState(false)
  const [rejecting, setRejecting] = useState<{ entryId: string | null } | null>(null)
  const [rejectReason, setRejectReason] = useState('')
  const [params, setParams] = useSearchParams()
  const [gridDirty, setGridDirty] = useState(false)
  const [viewing, setViewing] = useState<string | null>(null)
  const scans = useTimesheetDocuments(sheet.timesheetId)
  const toast = useToast()

  const add = useAddEntry()
  const update = useUpdateEntry()
  const remove = useDeleteEntry()
  const submit = useSubmitTimesheet()
  const approve = useApproveTimesheet()
  const reject = useRejectTimesheet()
  const correct = useRequestCorrection()
  const requestVoid = useRequestVoid()
  const withdraw = useWithdrawCorrection()
  const approveCorrection = useApproveCorrection()
  const rejectCorrection = useRejectCorrection()

  const recorder = can('TimesheetRecord')
  const approver = can('TimesheetApprove')
  const editable = recorder && sheet.isEditable
  const canCorrect = recorder && sheet.status === 'Approved'
  const seePay =
    can('PayRateView', 'BillRateView') &&
    (sheet.status === 'Approved' || sheet.status === 'Invoiced')
  const zone = zoneAbbreviation(sheet.timeZoneId, sheet.weekStart)
  const errors = [
    add,
    update,
    remove,
    submit,
    approve,
    reject,
    correct,
    requestVoid,
    withdraw,
    approveCorrection,
    rejectCorrection,
  ]
    .map((m) => m.error)
    .find(Boolean)

  const live = sheet.entries.filter((e) => !e.isVoid)
  const scanList = scans.data ?? []
  const viewingScan = scanList.find((s) => s.documentId === viewing) ?? null
  const view = editable && params.get('view') !== 'detail' ? 'grid' : 'detail'

  function showView(next: 'grid' | 'detail') {
    if (next === 'detail' && gridDirty) {
      toast.show('Save or discard the changes in the grid first.', 'error')
      return
    }
    setParams(
      (p) => {
        const copy = new URLSearchParams(p)
        if (next === 'detail') copy.set('view', 'detail')
        else copy.delete('view')
        return copy
      },
      { replace: true },
    )
  }

  return (
    <div className="stack">
      <div className="row row-between">
        <div>
          <h1>{formatWeek(sheet.weekStart, sheet.weekEnd)}</h1>
          <p className="muted">
            {sheet.clinicianName} at {sheet.facilityName}. Times are {zone} ({sheet.timeZoneId}).
          </p>
        </div>
        <StatusBadge status={sheet.status} />
      </div>

      {errors != null && <ErrorState error={errors} />}

      {editable && (
        <div role="tablist" aria-label="How to enter shifts" className="tabs">
          <button
            role="tab"
            type="button"
            aria-selected={view === 'grid'}
            onClick={() => showView('grid')}
          >
            Week grid
          </button>
          <button
            role="tab"
            type="button"
            aria-selected={view === 'detail'}
            onClick={() => showView('detail')}
          >
            Detail
          </button>
        </div>
      )}

      {view === 'grid' && (
        <Card title={`Shifts (${formatHours(sheet.totalPaidMinutes)} paid)`}>
          <WeekGrid
            key={sheet.timesheetId}
            sheet={sheet}
            onDirtyChange={setGridDirty}
            scans={scanList}
          />
        </Card>
      )}

      {(editable || scanList.length > 0) && (
        <ScanCard
          sheetId={sheet.timesheetId}
          scans={scanList}
          editable={editable}
          viewing={viewing}
          onView={setViewing}
        />
      )}
      {viewingScan && (
        <ScanViewer
          sheetId={sheet.timesheetId}
          scan={viewingScan}
          onClose={() => setViewing(null)}
        />
      )}

      {view === 'detail' && (
        <Card
          title={`Shifts (${formatHours(sheet.totalPaidMinutes)} paid)`}
          actions={
            editable && mode.kind === 'none' ? (
              <Button variant="primary" onClick={() => setMode({ kind: 'add' })}>
                Add shift
              </Button>
            ) : canCorrect && mode.kind === 'none' ? (
              <Button onClick={() => setMode({ kind: 'addLate' })}>Request an added shift</Button>
            ) : undefined
          }
        >
          {mode.kind === 'add' && (
            <FormDialog title="Add a shift" onClose={() => setMode({ kind: 'none' })}>
              <ShiftForm
                defaultDay={sheet.weekStart}
                submitLabel="Save shift"
                busy={add.isPending}
                onCancel={() => setMode({ kind: 'none' })}
                onSubmit={(body) =>
                  add.mutate({ id, body }, { onSuccess: () => setMode({ kind: 'none' }) })
                }
              />
            </FormDialog>
          )}
          {mode.kind === 'edit' && (
            <FormDialog title="Edit shift" onClose={() => setMode({ kind: 'none' })}>
              <ShiftForm
                initial={mode.entry}
                defaultDay={sheet.weekStart}
                submitLabel="Save changes"
                busy={update.isPending}
                onCancel={() => setMode({ kind: 'none' })}
                onSubmit={(body) =>
                  update.mutate(
                    { id, entryId: mode.entry.shiftEntryId, body },
                    { onSuccess: () => setMode({ kind: 'none' }) },
                  )
                }
              />
            </FormDialog>
          )}
          {mode.kind === 'correct' && (
            <FormDialog title="Request a correction" onClose={() => setMode({ kind: 'none' })}>
              <ShiftForm
                initial={mode.entry}
                defaultDay={sheet.weekStart}
                requireReason
                submitLabel="Request correction"
                busy={correct.isPending}
                onCancel={() => setMode({ kind: 'none' })}
                onSubmit={(body, reason) =>
                  correct.mutate(
                    { id, body: { ...body, adjustsEntryId: mode.entry.shiftEntryId, reason } },
                    { onSuccess: () => setMode({ kind: 'none' }) },
                  )
                }
              />
            </FormDialog>
          )}
          {mode.kind === 'addLate' && (
            <FormDialog title="Request an added shift" onClose={() => setMode({ kind: 'none' })}>
              <ShiftForm
                defaultDay={sheet.weekStart}
                requireReason
                submitLabel="Request added shift"
                busy={correct.isPending}
                onCancel={() => setMode({ kind: 'none' })}
                onSubmit={(body, reason) =>
                  correct.mutate(
                    { id, body: { ...body, adjustsEntryId: null, reason } },
                    { onSuccess: () => setMode({ kind: 'none' }) },
                  )
                }
              />
            </FormDialog>
          )}

          {sheet.entries.length === 0 ? (
            <EmptyState>
              No shifts yet.{editable ? ' Use "Add shift" to enter one.' : ''}
            </EmptyState>
          ) : (
            <div className="table-wrap">
              <table>
                <EntriesHeader />
                <tbody>
                  {sheet.entries.map((entry) => (
                    <EntryRow
                      key={entry.shiftEntryId}
                      entry={entry}
                      actions={
                        <div className="row row-end">
                          {editable && !entry.isVoid && (
                            <>
                              <Button
                                variant="quiet"
                                onClick={() => setMode({ kind: 'edit', entry })}
                              >
                                Edit
                              </Button>
                              <Button variant="quiet" onClick={() => setConfirmDelete(entry)}>
                                Delete
                              </Button>
                            </>
                          )}
                          {canCorrect && !entry.isVoid && entry.correctionStatus !== 'Pending' && (
                            <>
                              <Button
                                variant="quiet"
                                onClick={() => setMode({ kind: 'correct', entry })}
                              >
                                Correct
                              </Button>
                              <Button variant="quiet" onClick={() => setConfirmVoid(entry)}>
                                Remove
                              </Button>
                            </>
                          )}
                          {recorder && entry.correctionStatus === 'Pending' && (
                            <Button
                              variant="quiet"
                              busy={withdraw.isPending}
                              onClick={() => withdraw.mutate({ id, entryId: entry.shiftEntryId })}
                            >
                              Withdraw
                            </Button>
                          )}
                          {approver && entry.correctionStatus === 'Pending' && (
                            <>
                              <Button
                                variant="primary"
                                busy={approveCorrection.isPending}
                                onClick={() =>
                                  approveCorrection.mutate({ id, entryId: entry.shiftEntryId })
                                }
                              >
                                Approve
                              </Button>
                              <Button
                                variant="danger"
                                onClick={() => setRejecting({ entryId: entry.shiftEntryId })}
                              >
                                Reject
                              </Button>
                            </>
                          )}
                        </div>
                      }
                    />
                  ))}
                </tbody>
              </table>
            </div>
          )}
          {live.length > 0 && (
            <p className="muted">Total paid time: {formatHours(sheet.totalPaidMinutes)}</p>
          )}
        </Card>
      )}

      <CredentialNotice sheet={sheet} />

      <ExpenseSection sheet={sheet} editable={editable} />

      {seePay && <PayCard id={id} />}

      {editable && (
        <div className="row row-end">
          <Button
            variant="primary"
            disabled={sheet.entries.length === 0 || gridDirty}
            title={gridDirty ? 'Save the week first' : undefined}
            onClick={() => setConfirmSubmit(true)}
          >
            Submit for approval
          </Button>
        </div>
      )}

      {can('TimesheetView', 'TimesheetApprove') && sheet.status !== 'Draft' && (
        <FlagReview id={id} canAcknowledge={approver} />
      )}

      {approver && sheet.status === 'Submitted' && (
        <Card title="Approval">
          <div className="row">
            <Button
              variant="primary"
              busy={approve.isPending}
              onClick={() =>
                sheet.approverAttestationRequired ? setConfirmApprove(true) : approve.mutate({ id })
              }
            >
              Approve timesheet
            </Button>
            <Button variant="danger" onClick={() => setRejecting({ entryId: null })}>
              Reject timesheet
            </Button>
          </div>
        </Card>
      )}

      <History id={id} status={sheet.status} />
      {can('AuditView') && <AuditPanel kind="Timesheet" id={id} />}

      <ConfirmDialog
        open={confirmDelete !== null}
        title="Delete this shift?"
        consequence={<p>The shift is removed from the draft. This cannot be undone.</p>}
        confirmLabel="Delete shift"
        danger
        busy={remove.isPending}
        onCancel={() => setConfirmDelete(null)}
        onConfirm={() =>
          confirmDelete &&
          remove.mutate(
            { id, entryId: confirmDelete.shiftEntryId },
            { onSettled: () => setConfirmDelete(null) },
          )
        }
      />
      <SignDialog
        open={confirmSubmit}
        title="Submit this timesheet?"
        intro="The approver is asked to review it. You cannot edit the week afterwards; later changes need a correction request that the approver must accept."
        statement={CLINICIAN_STATEMENT}
        nameRequired
        confirmLabel="Submit"
        busy={submit.isPending}
        error={submit.error}
        onCancel={() => setConfirmSubmit(false)}
        onConfirm={(fullName) =>
          submit.mutate(
            { id, body: { certified: true, fullName } },
            {
              onSuccess: () => setConfirmSubmit(false),
              onError: (err) => {
                // A missing receipt names the expense: close the dialog and take the person to it.
                const expenseId = expenseIdFromErrors((err as ApiError).errors)
                if (!expenseId) return
                setConfirmSubmit(false)
                const row = document.getElementById(expenseRowId(expenseId))
                row?.scrollIntoView({ block: 'center' })
                row?.focus()
              },
            },
          )
        }
      />
      <SignDialog
        open={confirmApprove}
        title="Approve this timesheet?"
        intro="You are confirming that these hours and expenses are accurate. Type your full name to sign."
        nameRequired
        confirmLabel="Approve"
        busy={approve.isPending}
        error={approve.error}
        onCancel={() => setConfirmApprove(false)}
        onConfirm={(fullName) =>
          approve.mutate({ id, body: { fullName } }, { onSuccess: () => setConfirmApprove(false) })
        }
      />
      <ConfirmDialog
        open={confirmVoid !== null}
        title="Request removal of this shift?"
        consequence={
          <>
            <p>The shift stays on the approved timesheet until the approver accepts the removal.</p>
            <Field label="Reason">
              {(fid) => (
                <textarea
                  id={fid}
                  value={voidReason}
                  onChange={(e) => setVoidReason(e.target.value)}
                />
              )}
            </Field>
          </>
        }
        confirmLabel="Request removal"
        danger
        busy={requestVoid.isPending}
        onCancel={() => setConfirmVoid(null)}
        onConfirm={() =>
          confirmVoid &&
          voidReason.trim().length >= 5 &&
          requestVoid.mutate(
            { id, entryId: confirmVoid.shiftEntryId, reason: voidReason.trim() },
            {
              onSuccess: () => {
                setVoidReason('')
                setConfirmVoid(null)
              },
            },
          )
        }
      />
      <ConfirmDialog
        open={rejecting !== null}
        title={rejecting?.entryId ? 'Reject this correction?' : 'Reject this timesheet?'}
        consequence={
          <>
            <p>
              The clinician sees your reason.{' '}
              {rejecting?.entryId ? '' : 'The week goes back to them for changes.'}
            </p>
            <Field label="Reason (at least 5 characters)">
              {(fid) => (
                <textarea
                  id={fid}
                  value={rejectReason}
                  onChange={(e) => setRejectReason(e.target.value)}
                />
              )}
            </Field>
          </>
        }
        confirmLabel="Reject"
        danger
        busy={reject.isPending || rejectCorrection.isPending}
        onCancel={() => setRejecting(null)}
        onConfirm={() => {
          if (!rejecting || rejectReason.trim().length < 5) return
          const done = {
            onSuccess: () => {
              setRejectReason('')
              setRejecting(null)
            },
          }
          if (rejecting.entryId)
            rejectCorrection.mutate(
              { id, entryId: rejecting.entryId, reason: rejectReason.trim() },
              done,
            )
          else reject.mutate({ id, reason: rejectReason.trim() }, done)
        }}
      />
    </div>
  )
}

function PayCard({ id }: { id: string }) {
  const pay = useTimesheetPay(id, true)
  return (
    <Card title="Pay and bill">
      {pay.isPending && <SkeletonRows rows={3} label="Loading pay..." />}
      {pay.isError && <ErrorState error={pay.error} />}
      {pay.data &&
        (pay.data.lines.length === 0 ? (
          <EmptyState>No calculated lines.</EmptyState>
        ) : (
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Rate</th>
                  <th className="num">Time</th>
                  <th className="num">Pay</th>
                  <th className="num">Bill</th>
                </tr>
              </thead>
              <tbody>
                {pay.data.lines.map((l, i) => (
                  <tr key={`${l.rateType}-${i}`}>
                    <td>{humanize(l.rateType)}</td>
                    <td className="num">
                      {l.units > 0 ? formatUnits(l.units) : formatHours(l.minutes)}
                    </td>
                    <td className="num">{l.payAmount == null ? '' : formatMoney(l.payAmount)}</td>
                    <td className="num">{l.billAmount == null ? '' : formatMoney(l.billAmount)}</td>
                  </tr>
                ))}
              </tbody>
              <tfoot>
                <tr>
                  <td colSpan={2}>Total</td>
                  <td className="num">
                    {pay.data.totalPay == null ? '' : formatMoney(pay.data.totalPay)}
                  </td>
                  <td className="num">
                    {pay.data.totalBill == null ? '' : formatMoney(pay.data.totalBill)}
                  </td>
                </tr>
              </tfoot>
            </table>
          </div>
        ))}
    </Card>
  )
}

function History({ id, status }: { id: string; status: string }) {
  const events = useApprovalEvents(id)
  const { can } = useAuth()
  const backup = useDownloadTimesheetBackup()
  return (
    <Card
      title="History"
      actions={
        status !== 'Draft' ? (
          <Button
            busy={backup.isPending}
            onClick={() =>
              backup.mutate(id, {
                onSuccess: (blob) => saveBlob(blob, `timesheet-backup-${id}.pdf`),
              })
            }
          >
            Download backup PDF
          </Button>
        ) : undefined
      }
    >
      {backup.isError && <ErrorState error={backup.error} />}
      {events.isPending && <SkeletonRows rows={3} label="Loading history..." />}
      {events.isError && <ErrorState error={events.error} retry={() => void events.refetch()} />}
      {events.data &&
        (events.data.length === 0 ? (
          <EmptyState>Nothing has happened yet.</EmptyState>
        ) : (
          <ul className="list">
            {events.data.map((e) => (
              <li key={e.approvalEventId}>
                <strong>{humanize(e.eventType)}</strong> by {e.actorName}
                {e.viaApprovalLink ? ' (by email link)' : ''}{' '}
                <span className="muted">{formatUtc(e.occurredUtc)}</span>
                {e.reason && <div className="muted">{e.reason}</div>}
              </li>
            ))}
          </ul>
        ))}
      <Signatures id={id} />
      <ClockPunches id={id} />
      {can('TimesheetView') && <SentMessages id={id} />}
    </Card>
  )
}

/** The clock punches behind the week's hours, with where each was made. Nothing is shown for a week that was typed in by hand. */
function ClockPunches({ id }: { id: string }) {
  const punches = useTimesheetPunches(id)
  if (!punches.data || punches.data.length === 0) return null
  return (
    <>
      <h3>Clock punches</h3>
      <div className="table-wrap">
        <table aria-label="Clock punches">
          <thead>
            <tr>
              <th>Punch</th>
              <th>When</th>
              <th>Location</th>
            </tr>
          </thead>
          <tbody>
            {punches.data.map((p) => (
              <tr key={p.clockPunchId}>
                <td>
                  <strong>{punchKindLabel(p.kind)}</strong>
                </td>
                <td>{formatDateTime(p.punchedLocal)}</td>
                <td className={p.outsideFence ? 'clock-flag' : 'muted'}>
                  {locationLabel(p.locationStatus, p.distanceMeters)}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  )
}

/** Who certified and who approved, with the wording each of them saw. */
function Signatures({ id }: { id: string }) {
  const signatures = useAttestations(id)
  if (!signatures.data || signatures.data.length === 0) return null
  return (
    <>
      <h3>Signatures</h3>
      <ul className="list" aria-label="Signatures">
        {signatures.data.map((a) => (
          <li key={a.attestationId}>
            <strong>{a.signerName}</strong> ({humanize(a.role)})
            {a.viaApprovalLink ? ' by email link' : ''}{' '}
            <span className="muted">{formatUtc(a.attestedUtc)}</span>
            <div className="muted">
              &ldquo;{a.statementText}&rdquo;
              {a.wasTyped ? ' Signed by typing their name.' : ' Recorded under the account name.'}
            </div>
          </li>
        ))}
      </ul>
    </>
  )
}

/** The emails and texts sent about this timesheet, one line each: who, how, and whether it arrived. */
function SentMessages({ id }: { id: string }) {
  const messages = useTimesheetMessages(id)
  if (!messages.data || messages.data.length === 0) return null
  return (
    <>
      <h3>Messages sent</h3>
      <ul className="list" aria-label="Messages sent about this timesheet">
        {messages.data.map((m) => (
          <li key={m.messageId}>
            <Link to={`/messages?m=${m.messageId}`}>{kindLabel(m)}</Link>: {deliverySummary(m)}{' '}
            <span className="muted">{formatUtc(m.createdUtc)}</span>
          </li>
        ))}
      </ul>
    </>
  )
}
