import { useState } from 'react'
import { useIssueInvoice, useRecordInvoicePayment } from '../lib/queries'
import type { PaymentMethod } from '../lib/api'
import { PAYMENT_METHODS } from '../lib/invoices'
import { formatMoney, todayIso } from '../lib/format'
import { ConfirmDialog, ErrorState, Field, Toggle } from './ui'
import { useToast } from './toastContext'

/** Issuing an invoice: the number, the lock on its timesheets, and whether the billing contacts are emailed now. */
export function IssueInvoiceDialog({
  invoice,
  onClose,
}: {
  invoice: { invoiceId: string; facilityName: string }
  onClose: () => void
}) {
  const issue = useIssueInvoice()
  const toast = useToast()
  const [email, setEmail] = useState(true)

  return (
    <ConfirmDialog
      open
      title="Issue this invoice?"
      consequence={
        <>
          <p>
            {invoice.facilityName} gets the next invoice number and the timesheets on it are marked
            invoiced. The number is never reused, even if you void it. If online payments are on,
            the invoice carries a link to pay by card or bank transfer.
          </p>
          <Toggle
            checked={email}
            onChange={setEmail}
            label="Email the invoice and the timesheet backup to the billing contacts"
          />
          {issue.isError && <ErrorState error={issue.error} />}
        </>
      }
      confirmLabel="Issue invoice"
      busy={issue.isPending}
      onCancel={onClose}
      onConfirm={() =>
        issue.mutate(
          { id: invoice.invoiceId, emailToBilling: email },
          {
            onSuccess: (done) => {
              toast.show(
                `Issued ${done.invoiceNumber ?? 'invoice'} to ${invoice.facilityName}${
                  done.sentUtc ? ' and emailed it' : ''
                }.`,
              )
              onClose()
            },
          },
        )
      }
    />
  )
}

/** Money received outside the payment page: how much, when, how, and the check number or reference. */
export function RecordPaymentDialog({
  invoice,
  onClose,
}: {
  invoice: { invoiceId: string; invoiceNumber?: string | null; amountDue: number }
  onClose: () => void
}) {
  const record = useRecordInvoicePayment()
  const toast = useToast()
  const [amount, setAmount] = useState(invoice.amountDue.toFixed(2))
  const [date, setDate] = useState(todayIso())
  const [method, setMethod] = useState<PaymentMethod>('Check')
  const [reference, setReference] = useState('')
  const value = Number(amount)
  const valid = Number.isFinite(value) && value > 0 && value <= invoice.amountDue && date !== ''

  return (
    <ConfirmDialog
      open
      title="Record a payment"
      consequence={
        <>
          <p>
            {formatMoney(invoice.amountDue)} is due on {invoice.invoiceNumber ?? 'this invoice'}.
            The invoice is marked paid once payments cover it.
          </p>
          <div className="form-grid">
            <Field label="Amount received">
              {(id) => (
                <input
                  id={id}
                  inputMode="decimal"
                  value={amount}
                  onChange={(e) => setAmount(e.target.value)}
                />
              )}
            </Field>
            <Field label="Date received">
              {(id) => (
                <input
                  id={id}
                  type="date"
                  max={todayIso()}
                  value={date}
                  onChange={(e) => setDate(e.target.value)}
                />
              )}
            </Field>
            <Field label="How it was paid">
              {(id) => (
                <select
                  id={id}
                  value={method}
                  onChange={(e) => setMethod(e.target.value as PaymentMethod)}
                >
                  {PAYMENT_METHODS.map((m) => (
                    <option key={m.value} value={m.value}>
                      {m.label}
                    </option>
                  ))}
                </select>
              )}
            </Field>
            <Field label="Check number or reference">
              {(id) => (
                <input
                  id={id}
                  maxLength={200}
                  value={reference}
                  onChange={(e) => setReference(e.target.value)}
                />
              )}
            </Field>
          </div>
          {record.isError && <ErrorState error={record.error} />}
        </>
      }
      confirmLabel="Record payment"
      disabled={!valid}
      busy={record.isPending}
      onCancel={onClose}
      onConfirm={() =>
        record.mutate(
          {
            id: invoice.invoiceId,
            body: {
              amount: Math.round(value * 100) / 100,
              receivedDate: date,
              method,
              reference: reference.trim() || null,
            },
          },
          {
            onSuccess: (done) => {
              toast.show(
                done.status === 'Paid'
                  ? `${done.invoiceNumber ?? 'Invoice'} is paid in full.`
                  : `Recorded ${formatMoney(value)}; ${formatMoney(done.amountDue)} still due.`,
              )
              onClose()
            },
          },
        )
      }
    />
  )
}
