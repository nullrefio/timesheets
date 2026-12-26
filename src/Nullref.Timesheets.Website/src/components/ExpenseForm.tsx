import { useState } from 'react'
import type { FormEvent } from 'react'
import type { Expense, ExpenseType, SaveExpense } from '../lib/api'
import { mileageAmount, rateText } from '../lib/expenses'
import { formatMoney, humanize } from '../lib/format'
import { useMileageQuote } from '../lib/queries'
import { Button, ErrorState, Field, Toggle } from './ui'

const TYPES: ExpenseType[] = ['Mileage', 'Travel', 'Lodging', 'Meals', 'Other']

export interface ExpenseFormValue extends SaveExpense {
  reason?: string
}

/**
 * Add an expense, or (with `requireReason`) ask to correct an approved one. Mileage has no amount to type: the server works it out
 * from the miles and the rate in force on the date, and the form shows the same sum read-only so there is no surprise.
 */
export function ExpenseForm({
  timesheetId,
  weekStart,
  weekEnd,
  initial,
  requireReason,
  submitLabel,
  busy,
  error,
  onSubmit,
  onCancel,
}: {
  timesheetId: string
  weekStart: string
  weekEnd: string
  initial?: Expense
  requireReason?: boolean
  submitLabel: string
  busy?: boolean
  error?: unknown
  onSubmit: (value: ExpenseFormValue) => void
  onCancel: () => void
}) {
  const [expenseType, setExpenseType] = useState<ExpenseType>(initial?.expenseType ?? 'Mileage')
  const [date, setDate] = useState(initial?.expenseDate ?? weekStart)
  const [description, setDescription] = useState(initial?.description ?? '')
  const [amount, setAmount] = useState(
    initial && initial.expenseType !== 'Mileage' ? String(initial.amount) : '',
  )
  const [miles, setMiles] = useState(initial?.miles != null ? String(initial.miles) : '')
  const [fromText, setFromText] = useState(initial?.fromText ?? '')
  const [toText, setToText] = useState(initial?.toText ?? '')
  const [billable, setBillable] = useState(initial?.isBillable ?? true)
  const [reason, setReason] = useState('')

  const isMileage = expenseType === 'Mileage'
  const quote = useMileageQuote(timesheetId, date, isMileage)
  const rate = quote.data?.ratePerMile
  const milesNumber = Number(miles)
  const worked =
    isMileage && rate != null && milesNumber > 0 ? mileageAmount(milesNumber, rate) : null

  function submit(event: FormEvent) {
    event.preventDefault()
    const body: ExpenseFormValue = {
      expenseType,
      expenseDate: date,
      description: description.trim(),
      amount: isMileage ? null : Number(amount) || 0,
      miles: isMileage ? milesNumber || 0 : null,
      fromText: isMileage && fromText.trim() ? fromText.trim() : null,
      toText: isMileage && toText.trim() ? toText.trim() : null,
      isBillable: billable,
    }
    if (requireReason) body.reason = reason.trim()
    onSubmit(body)
  }

  return (
    <form className="stack" onSubmit={submit}>
      <div className="form-grid">
        <Field label="Type">
          {(fid) => (
            <select
              id={fid}
              value={expenseType}
              onChange={(e) => setExpenseType(e.target.value as ExpenseType)}
            >
              {TYPES.map((t) => (
                <option key={t} value={t}>
                  {humanize(t)}
                </option>
              ))}
            </select>
          )}
        </Field>
        <Field label="Date">
          {(fid) => (
            <input
              id={fid}
              type="date"
              required
              min={weekStart}
              max={weekEnd}
              value={date}
              onChange={(e) => setDate(e.target.value)}
            />
          )}
        </Field>
        <Field label="Description">
          {(fid) => (
            <input
              id={fid}
              required
              maxLength={200}
              value={description}
              onChange={(e) => setDescription(e.target.value)}
            />
          )}
        </Field>
        {isMileage && (
          <>
            <Field label="Miles">
              {(fid) => (
                <input
                  id={fid}
                  type="number"
                  min={0.1}
                  max={5000}
                  step="0.1"
                  required
                  value={miles}
                  onChange={(e) => setMiles(e.target.value)}
                />
              )}
            </Field>
            <Field label="From (optional)">
              {(fid) => (
                <input
                  id={fid}
                  maxLength={200}
                  value={fromText}
                  onChange={(e) => setFromText(e.target.value)}
                />
              )}
            </Field>
            <Field label="To (optional)">
              {(fid) => (
                <input
                  id={fid}
                  maxLength={200}
                  value={toText}
                  onChange={(e) => setToText(e.target.value)}
                />
              )}
            </Field>
          </>
        )}
        {isMileage ? (
          <Field
            label="Amount (USD)"
            hint={
              rate != null
                ? `${milesNumber > 0 ? `${milesNumber} mi` : 'Miles'} × ${rateText(rate)} per mile. Worked out when you save.`
                : 'Miles times the mileage rate for that date.'
            }
          >
            {(fid) => <input id={fid} readOnly value={worked == null ? '' : formatMoney(worked)} />}
          </Field>
        ) : (
          <Field label="Amount (USD)">
            {(fid) => (
              <input
                id={fid}
                type="number"
                min={0.01}
                step="0.01"
                required
                value={amount}
                onChange={(e) => setAmount(e.target.value)}
              />
            )}
          </Field>
        )}
      </div>
      <Toggle checked={billable} onChange={setBillable} label="Bill this to the facility" />
      {requireReason && (
        <Field label="Reason for the correction" hint="The approver sees this.">
          {(fid) => (
            <textarea
              id={fid}
              required
              minLength={3}
              maxLength={500}
              value={reason}
              onChange={(e) => setReason(e.target.value)}
            />
          )}
        </Field>
      )}
      {error != null && <ErrorState error={error} />}
      <div className="row row-end">
        <Button onClick={onCancel}>Cancel</Button>
        <Button type="submit" variant="primary" busy={busy}>
          {submitLabel}
        </Button>
      </div>
    </form>
  )
}
