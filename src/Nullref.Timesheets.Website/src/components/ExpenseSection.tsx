import { useState } from 'react'
import type { Expense, Timesheet } from '../lib/api'
import { useAuth } from '../auth/auth'
import { expenseRowId, groupExpenses, mileageBasis, toCorrectionBody } from '../lib/expenses'
import { formatDate, formatMoney, humanize, sumMoney } from '../lib/format'
import {
  useAddExpense,
  useApproveExpenseCorrection,
  useDeleteExpense,
  useDeleteReceipt,
  useExpenses,
  useRejectExpenseCorrection,
  useRequestExpenseCorrection,
  useRequestExpenseVoid,
  useUploadReceipt,
  useWithdrawExpenseCorrection,
} from '../lib/queries'
import { ExpenseForm } from './ExpenseForm'
import { ReceiptThumb } from './ReceiptThumb'
import { SkeletonRows } from './Skeletons'
import { StatusBadge } from './StatusBadge'
import { Button, Card, ConfirmDialog, EmptyState, ErrorState, Field, FormDialog } from './ui'

const MAX_RECEIPT_BYTES = 5 * 1024 * 1024

type Mode = { kind: 'add' } | { kind: 'correct'; expense: Expense } | null

/** What a row says about itself: its type and date, what it is for, and for mileage the miles, rate and trip. */
function Summary({ e }: { e: Expense }) {
  const basis = mileageBasis(e)
  const trip = e.fromText || e.toText ? `${e.fromText ?? '?'} to ${e.toText ?? '?'}` : null
  return (
    <span>
      <strong>{humanize(e.expenseType)}</strong> {formatDate(e.expenseDate)}: {e.description}
      {basis ? ` (${basis}${trip ? `, ${trip}` : ''})` : ''}
      {e.isBillable ? '' : ' (not billed)'}
    </span>
  )
}

export function ExpenseSection({ sheet, editable }: { sheet: Timesheet; editable: boolean }) {
  const id = sheet.timesheetId
  const { can } = useAuth()
  const recorder = can('TimesheetRecord')
  const approver = can('TimesheetApprove')
  const canCorrect = recorder && (sheet.status === 'Approved' || sheet.status === 'Invoiced')

  const expenses = useExpenses(id)
  const add = useAddExpense()
  const remove = useDeleteExpense()
  const upload = useUploadReceipt()
  const removeReceipt = useDeleteReceipt()
  const correct = useRequestExpenseCorrection()
  const requestVoid = useRequestExpenseVoid()
  const withdraw = useWithdrawExpenseCorrection()
  const approve = useApproveExpenseCorrection()
  const reject = useRejectExpenseCorrection()

  const [mode, setMode] = useState<Mode>(null)
  const [toDelete, setToDelete] = useState<string | null>(null)
  const [voiding, setVoiding] = useState<Expense | null>(null)
  const [rejecting, setRejecting] = useState<Expense | null>(null)
  const [reason, setReason] = useState('')
  const [fileError, setFileError] = useState<string | null>(null)

  const grouped = expenses.data ? groupExpenses(expenses.data) : null
  const total = grouped ? sumMoney(grouped.groups.map((g) => g.current.amount)) : null

  function pick(expenseId: string, files: FileList | null) {
    const file = files?.[0]
    setFileError(null)
    if (!file) return
    if (file.size > MAX_RECEIPT_BYTES) {
      setFileError('That file is larger than 5 MB. Choose a smaller photo or PDF.')
      return
    }
    upload.mutate({ id, expenseId, file })
  }

  const attach = (e: Expense) => (
    <label className="btn">
      Attach receipt
      <input
        className="skip"
        type="file"
        accept="image/*,application/pdf"
        onChange={(ev) => {
          pick(e.expenseId, ev.target.files)
          ev.target.value = ''
        }}
      />
    </label>
  )

  const receipts = (e: Expense, removable: boolean) =>
    e.receipts.length === 0 ? (
      <div className="muted">No receipt</div>
    ) : (
      <div className="receipt-thumbs">
        {e.receipts.map((r) => (
          <span key={r.receiptId} className="receipt-item">
            <ReceiptThumb timesheetId={id} expenseId={e.expenseId} receipt={r} />
            {removable && (
              <Button
                variant="quiet"
                aria-label={`Remove receipt ${r.fileName}`}
                onClick={() =>
                  removeReceipt.mutate({ id, expenseId: e.expenseId, receiptId: r.receiptId })
                }
              >
                Remove
              </Button>
            )}
          </span>
        ))}
      </div>
    )

  const failed = [
    add,
    remove,
    upload,
    removeReceipt,
    correct,
    requestVoid,
    withdraw,
    approve,
    reject,
  ]
    .map((m) => m.error)
    .find(Boolean)

  return (
    <Card
      title={`Expenses${total != null ? ` (${formatMoney(total)})` : ''}`}
      actions={
        editable && mode === null ? (
          <Button onClick={() => setMode({ kind: 'add' })}>Add expense</Button>
        ) : undefined
      }
    >
      {mode?.kind === 'add' && (
        <FormDialog title="Add an expense" onClose={() => setMode(null)}>
          <ExpenseForm
            timesheetId={id}
            weekStart={sheet.weekStart}
            weekEnd={sheet.weekEnd}
            submitLabel="Save expense"
            busy={add.isPending}
            error={add.error}
            onCancel={() => setMode(null)}
            onSubmit={(value) =>
              add.mutate({ id, body: value }, { onSuccess: () => setMode(null) })
            }
          />
        </FormDialog>
      )}
      {failed != null && mode === null && <ErrorState error={failed} />}
      {fileError && (
        <p role="alert" className="state state-error">
          {fileError}
        </p>
      )}
      {expenses.isPending && <SkeletonRows rows={2} label="Loading expenses..." />}
      {expenses.isError && (
        <ErrorState error={expenses.error} retry={() => void expenses.refetch()} />
      )}
      {grouped &&
        (grouped.groups.length === 0 && grouped.orphanPending.length === 0 ? (
          <EmptyState>No expenses.</EmptyState>
        ) : (
          <ul className="list">
            {grouped.groups.map(({ current: e, pending }) => (
              <li
                key={e.expenseId}
                id={expenseRowId(e.expenseId)}
                tabIndex={-1}
                className={e.needsReceipt ? 'expense-missing' : undefined}
              >
                <div className="row row-between">
                  <Summary e={e} />
                  <span>{formatMoney(e.amount)}</span>
                </div>
                {receipts(e, editable)}
                {e.needsReceipt && (
                  <p role="alert" className="expense-alert">
                    <span className="badge badge-warning">Receipt required</span> Expenses over{' '}
                    {formatMoney(e.receiptRequiredOver)} need a receipt before the timesheet can be
                    submitted.
                  </p>
                )}
                {editable && (
                  <div className="row">
                    {attach(e)}
                    <Button variant="quiet" onClick={() => setToDelete(e.expenseId)}>
                      Delete
                    </Button>
                  </div>
                )}
                {canCorrect && !pending && (
                  <div className="row">
                    <Button
                      variant="quiet"
                      onClick={() => setMode({ kind: 'correct', expense: e })}
                    >
                      Correct
                    </Button>
                    <Button variant="quiet" onClick={() => setVoiding(e)}>
                      Remove
                    </Button>
                  </div>
                )}
                {pending && (
                  <div className="expense-pending">
                    <div className="row row-between">
                      <span>
                        <StatusBadge status="Pending" />{' '}
                        {pending.isVoid
                          ? 'Removal requested'
                          : `Change requested: ${formatMoney(pending.amount)}${
                              mileageBasis(pending) ? ` (${mileageBasis(pending)})` : ''
                            }`}
                      </span>
                    </div>
                    <p className="muted">Reason: {pending.adjustmentReason}</p>
                    {recorder && receipts(pending, true)}
                    <div className="row">
                      {recorder && !pending.isVoid && attach(pending)}
                      {recorder && (
                        <Button
                          variant="quiet"
                          busy={withdraw.isPending}
                          onClick={() => withdraw.mutate({ id, correctionId: pending.expenseId })}
                        >
                          Withdraw
                        </Button>
                      )}
                      {approver && (
                        <>
                          <Button
                            variant="primary"
                            busy={approve.isPending}
                            onClick={() => approve.mutate({ id, correctionId: pending.expenseId })}
                          >
                            Approve
                          </Button>
                          <Button variant="danger" onClick={() => setRejecting(pending)}>
                            Reject
                          </Button>
                        </>
                      )}
                    </div>
                  </div>
                )}
              </li>
            ))}
          </ul>
        ))}
      {grouped && grouped.history.length > 0 && (
        <details className="expense-history">
          <summary>Earlier versions ({grouped.history.length})</summary>
          <ul className="list">
            {grouped.history.map((e) => (
              <li key={e.expenseId}>
                <div className="row row-between">
                  <Summary e={e} />
                  <span>
                    {e.correctionStatus !== 'NotApplicable' && (
                      <StatusBadge status={e.correctionStatus} />
                    )}{' '}
                    {e.isVoid ? 'Removed' : formatMoney(e.amount)}
                  </span>
                </div>
                {e.adjustmentReason && <p className="muted">Reason: {e.adjustmentReason}</p>}
              </li>
            ))}
          </ul>
        </details>
      )}
      {mode?.kind === 'correct' && (
        <FormDialog title="Request a correction" onClose={() => setMode(null)}>
          <ExpenseForm
            timesheetId={id}
            weekStart={sheet.weekStart}
            weekEnd={sheet.weekEnd}
            initial={mode.expense}
            requireReason
            submitLabel="Request correction"
            busy={correct.isPending}
            error={correct.error}
            onCancel={() => setMode(null)}
            onSubmit={(value) =>
              correct.mutate(
                { id, expenseId: mode.expense.expenseId, body: toCorrectionBody(value) },
                { onSuccess: () => setMode(null) },
              )
            }
          />
        </FormDialog>
      )}
      <ConfirmDialog
        open={toDelete !== null}
        title="Delete this expense?"
        consequence={
          <p>The expense and its receipts are removed from the draft. This cannot be undone.</p>
        }
        confirmLabel="Delete expense"
        danger
        busy={remove.isPending}
        onCancel={() => setToDelete(null)}
        onConfirm={() =>
          toDelete &&
          remove.mutate({ id, expenseId: toDelete }, { onSettled: () => setToDelete(null) })
        }
      />
      <ConfirmDialog
        open={voiding !== null}
        title="Remove this expense?"
        consequence={
          <>
            <p>
              The expense stays on the approved timesheet until the approver accepts the removal. If
              it was already invoiced or paid, the amount is credited on the next invoice and
              payroll batch.
            </p>
            <Field label="Reason for removal (at least 5 characters)">
              {(fid) => (
                <textarea id={fid} value={reason} onChange={(e) => setReason(e.target.value)} />
              )}
            </Field>
          </>
        }
        confirmLabel="Request removal"
        busy={requestVoid.isPending}
        onCancel={() => setVoiding(null)}
        onConfirm={() => {
          if (!voiding || reason.trim().length < 5) return
          requestVoid.mutate(
            { id, expenseId: voiding.expenseId, reason: reason.trim() },
            {
              onSuccess: () => {
                setReason('')
                setVoiding(null)
              },
            },
          )
        }}
      />
      <ConfirmDialog
        open={rejecting !== null}
        title="Reject this expense correction?"
        consequence={
          <>
            <p>The clinician sees your reason. The expense stays as it was approved.</p>
            <Field label="Reason for rejection (at least 5 characters)">
              {(fid) => (
                <textarea id={fid} value={reason} onChange={(e) => setReason(e.target.value)} />
              )}
            </Field>
          </>
        }
        confirmLabel="Reject"
        danger
        busy={reject.isPending}
        onCancel={() => setRejecting(null)}
        onConfirm={() => {
          if (!rejecting || reason.trim().length < 5) return
          reject.mutate(
            { id, correctionId: rejecting.expenseId, reason: reason.trim() },
            {
              onSuccess: () => {
                setReason('')
                setRejecting(null)
              },
            },
          )
        }}
      />
    </Card>
  )
}
