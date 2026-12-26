import { Link } from 'react-router-dom'
import { useAuth } from '../auth/auth'
import type { EarningsWeek } from '../lib/api'
import { useEarnings } from '../lib/queries'
import { formatDate, formatHours, formatMoney, formatWeek, humanize } from '../lib/format'
import { Card, EmptyState, ErrorState, PageHeader } from '../components/ui'
import { SkeletonRows } from '../components/Skeletons'

const addDays = (iso: string, days: number) => {
  const d = new Date(`${iso}T00:00:00Z`)
  d.setUTCDate(d.getUTCDate() + days)
  return d.toISOString().slice(0, 10)
}

/** A clinician's own gross pay: this week, the last pay, the year so far, the next pay date and a row per week. */
export default function Earnings() {
  const { user } = useAuth()
  const earnings = useEarnings(!!user?.clinicianId)
  if (user && !user.clinicianId) {
    return (
      <div className="stack">
        <PageHeader title="My earnings" />
        <EmptyState>
          Your account is not linked to a clinician, so there are no earnings to show.
        </EmptyState>
      </div>
    )
  }
  return (
    <div className="stack">
      <PageHeader
        title="My earnings"
        subtitle="Gross pay only. Tax and withholding are handled by the payroll provider."
      />
      {earnings.isPending && <SkeletonRows label="Loading your earnings..." />}
      {earnings.isError && (
        <ErrorState error={earnings.error} retry={() => void earnings.refetch()} />
      )}
      {earnings.data && <EarningsBody data={earnings.data} />}
    </div>
  )
}

function EarningsBody({ data }: { data: NonNullable<ReturnType<typeof useEarnings>['data']> }) {
  const week = data.thisWeek
  return (
    <>
      <dl className="kpis" aria-label="Earnings summary">
        <div className="kpi">
          <dt>This week{week?.isProjection ? ' (projected)' : ''}</dt>
          <dd className="kpi-value">{week ? formatMoney(week.gross) : '-'}</dd>
          <dd className="kpi-note">
            {week
              ? `${formatHours(week.minutes)} h${week.isProjection ? ', not approved yet' : ', approved'}`
              : 'No timesheet for this week yet'}
          </dd>
        </div>
        <div className="kpi">
          <dt>Last pay</dt>
          <dd className="kpi-value">{data.lastPay ? formatMoney(data.lastPay.gross) : '-'}</dd>
          <dd className="kpi-note">
            {data.lastPay
              ? `Paid ${formatDate(data.lastPay.payDate)} for ${formatDate(data.lastPay.periodStart)} to ${formatDate(data.lastPay.periodEnd)}${data.lastPay.reimbursements > 0 ? `, plus ${formatMoney(data.lastPay.reimbursements)} reimbursed` : ''}`
              : 'Nothing has been paid through this system yet'}
          </dd>
        </div>
        <div className="kpi">
          <dt>Year to date</dt>
          <dd className="kpi-value">{formatMoney(data.yearToDateGross)}</dd>
          <dd className="kpi-note">Approved weeks in {data.year}</dd>
        </div>
        <div className="kpi">
          <dt>Next pay date</dt>
          <dd className="kpi-value">{data.nextPayDate ? formatDate(data.nextPayDate) : '-'}</dd>
          <dd className="kpi-note">
            {data.nextPayDate
              ? humanize(data.payFrequency)
              : 'Your agency has not entered a pay schedule yet'}
          </dd>
        </div>
      </dl>

      <Card title={`Year to date by kind of pay (${data.year})`}>
        {data.yearToDate.length === 0 ? (
          <EmptyState>No approved weeks yet this year</EmptyState>
        ) : (
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Kind of pay</th>
                  <th className="num">Hours</th>
                  <th className="num">Gross</th>
                </tr>
              </thead>
              <tbody>
                {data.yearToDate.map((r) => (
                  <tr key={r.rateType}>
                    <td>
                      {humanize(r.rateType)}
                      {r.isStipend ? ' (stipend)' : ''}
                    </td>
                    <td className="num">{r.isStipend ? '' : formatHours(r.minutes)}</td>
                    <td className="num">{formatMoney(r.amount)}</td>
                  </tr>
                ))}
              </tbody>
              <tfoot>
                <tr>
                  <th scope="row" colSpan={2}>
                    Total gross
                  </th>
                  <td className="num">{formatMoney(data.yearToDateGross)}</td>
                </tr>
              </tfoot>
            </table>
          </div>
        )}
      </Card>

      <Card title="Week by week">
        {data.weeks.length === 0 ? (
          <EmptyState>No timesheets in the last 26 weeks</EmptyState>
        ) : (
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Week</th>
                  <th>Facility</th>
                  <th>Status</th>
                  <th className="num">Hours</th>
                  <th className="num">Gross</th>
                </tr>
              </thead>
              <tbody>
                {data.weeks.map((w) => (
                  <WeekRow key={w.timesheetId} week={w} />
                ))}
              </tbody>
            </table>
          </div>
        )}
        <p className="muted">
          Weeks that are not approved yet show a projection from the hours entered so far; the
          approved amount may differ.
        </p>
      </Card>
    </>
  )
}

function WeekRow({ week }: { week: EarningsWeek }) {
  return (
    <tr>
      <td>
        <Link to={`/timesheets/${week.timesheetId}`}>
          {formatWeek(week.weekStart, addDays(week.weekStart, 6))}
        </Link>
      </td>
      <td>{week.facilityName}</td>
      <td>{humanize(week.status)}</td>
      <td className="num">{formatHours(week.minutes)}</td>
      <td className="num">
        {week.gross === null || week.gross === undefined ? '-' : formatMoney(week.gross)}
        {week.isProjection && week.gross !== null && week.gross !== undefined ? ' (projected)' : ''}
      </td>
    </tr>
  )
}
