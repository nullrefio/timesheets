import { Link } from 'react-router-dom'
import type { InvoiceLineSource } from '../lib/api'
import {
  formatDate,
  formatDateTime,
  formatHours,
  formatMoney,
  formatUtc,
  humanize,
} from '../lib/format'
import { useInvoiceLineSource } from '../lib/queries'
import { ErrorState, InfoDialog, Spinner } from './ui'

/** "Where did this come from": the timesheet, the shifts, the rate, the rule and who approved and signed behind one invoice line. */
export function LineSourceDialog({
  invoiceId,
  lineId,
  onClose,
}: {
  invoiceId: string
  lineId: string
  onClose: () => void
}) {
  const source = useInvoiceLineSource(invoiceId, lineId)
  return (
    <InfoDialog title="Where did this come from?" onClose={onClose}>
      {source.isPending && <Spinner label="Looking up the line" />}
      {source.isError && <ErrorState error={source.error} retry={() => void source.refetch()} />}
      {source.data && <LineSourceBody source={source.data} />}
    </InfoDialog>
  )
}

export function LineSourceBody({ source }: { source: InvoiceLineSource }) {
  const a = source.approval
  return (
    <div className="stack line-source">
      <p>
        <strong>{source.description}</strong> — {formatMoney(source.amount)}
      </p>
      {source.note && <p className="muted">{source.note}</p>}

      {source.timesheetId && (
        <dl className="facts">
          <dt>Timesheet</dt>
          <dd>
            <Link to={`/timesheets/${source.timesheetId}`}>
              {source.clinicianName}
              {source.weekStart ? `, week of ${formatDate(source.weekStart)}` : ''}
            </Link>
            {source.facilityName ? ` at ${source.facilityName}` : ''}
          </dd>
        </dl>
      )}

      {source.shifts.length > 0 && (
        <section aria-label="Shifts">
          <h3>Shifts on the timesheet</h3>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Start</th>
                  <th>End</th>
                  <th className="num">Break</th>
                  <th className="num">Paid</th>
                  <th>Kind</th>
                </tr>
              </thead>
              <tbody>
                {source.shifts.map((s) => (
                  <tr key={s.start}>
                    <td>{formatDateTime(s.start)}</td>
                    <td>{formatDateTime(s.end)}</td>
                    <td className="num">{s.unpaidBreakMinutes} min</td>
                    <td className="num">{formatHours(s.paidMinutes)}</td>
                    <td>
                      {humanize(s.shiftType)}
                      {s.isCorrection ? ' (corrected)' : ''}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </section>
      )}

      {source.expense && (
        <p>
          {humanize(source.expense.expenseType)} expense on {formatDate(source.expense.expenseDate)}
          : {source.expense.description} ({formatMoney(source.expense.billAmount)} billed
          {source.expense.receiptCount > 0
            ? `, ${source.expense.receiptCount} receipt${source.expense.receiptCount === 1 ? '' : 's'}`
            : ''}
          ).
        </p>
      )}

      {source.rate && (
        <p>
          <strong>Rate.</strong> {humanize(source.rate.rateType)} on the rate card{' '}
          {source.rate.rateCardName ? `"${source.rate.rateCardName}"` : 'in force'} (from{' '}
          {formatDate(source.rate.effectiveFrom)}
          {source.rate.effectiveTo ? ` to ${formatDate(source.rate.effectiveTo)}` : ''}); the card
          bills {formatMoney(source.rate.cardBillRate)} an hour now.
        </p>
      )}

      {source.overtimeRule && source.overtimeRuleDescription && (
        <p>
          <strong>Overtime rule.</strong> {humanize(source.overtimeRule)}:{' '}
          {source.overtimeRuleDescription}
        </p>
      )}
      {source.ruleApplied && !source.ruleApplied.startsWith('Overtime rule') && (
        <p>{source.ruleApplied}</p>
      )}

      {a && (
        <p>
          <strong>Approval.</strong>{' '}
          {a.approvedByName
            ? `Approved by ${a.approvedByName}${a.approvedViaLink ? ' from the emailed link' : ''}${a.approvedUtc ? ` on ${formatUtc(a.approvedUtc)}` : ''}.`
            : 'Not approved.'}
          {a.approverSignedName ? ` Signed as ${a.approverSignedName}.` : ''}
          {a.approverIpAddress ? ` From ${a.approverIpAddress}.` : ''}
          {a.clinicianSignedName
            ? ` The clinician signed as ${a.clinicianSignedName}${a.clinicianSignedUtc ? ` on ${formatUtc(a.clinicianSignedUtc)}` : ''}.`
            : ''}
        </p>
      )}
    </div>
  )
}
