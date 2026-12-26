import { useState } from 'react'
import { Link } from 'react-router-dom'
import type {
  ReportCycleStep,
  ReportCycleStepName,
  ReportOvertimeLeak,
  ReportOvertimeRow,
  ReportRiskStageName,
  ReportSummary,
} from '../lib/api'
import {
  formatDate,
  formatMoney,
  formatMoneyWhole,
  formatPercent,
  humanize,
  sumMoney,
} from '../lib/format'
import { expectedIn, fillGaps, marginLink } from '../lib/overview'
import type { MarginView } from '../lib/overview'
import { Button, Card, EmptyState } from './ui'
import { FlagBadge } from './FlagBadge'
import { Kpi } from './Kpi'
import { SegmentedBar, Sparkline, StackedBars } from './charts'
import type { ChartSeries } from './charts'
import { formatCompactMoney } from './charts/scale'

type Margin = NonNullable<ReportSummary['margin']>
type CashForecast = NonNullable<ReportSummary['cashForecast']>
type Dso = NonNullable<ReportSummary['dso']>
type RevenueAtRisk = NonNullable<ReportSummary['revenueAtRisk']>
type CycleTime = ReportSummary['cycleTime']
type OvertimeExposure = ReportSummary['overtimeExposure']
type Credentials = NonNullable<ReportSummary['credentialsExpiring']>

/** A little two-way switch used by cards that show the same figures sliced differently. */
function Switch<T extends string>({
  label,
  value,
  options,
  onChange,
}: {
  label: string
  value: T
  options: { value: T; label: string }[]
  onChange: (value: T) => void
}) {
  return (
    <div className="seg" role="group" aria-label={label}>
      {options.map((o) => (
        <button
          key={o.value}
          type="button"
          className="seg-btn"
          aria-pressed={value === o.value}
          onClick={() => onChange(o.value)}
        >
          {o.label}
        </button>
      ))}
    </div>
  )
}

// ---- margin ----------------------------------------------------------------------------------------------------------------

const MARGIN_VIEWS: { value: MarginView; label: string }[] = [
  { value: 'facility', label: 'Facility' },
  { value: 'clinician', label: 'Clinician' },
  { value: 'manager', label: 'Account manager' },
]

const SHOWN_ROWS = 8

export function MarginCard({ margin }: { margin: Margin }) {
  const [view, setView] = useState<MarginView>('facility')
  const [all, setAll] = useState(false)
  const rows =
    view === 'facility'
      ? margin.byFacility
      : view === 'clinician'
        ? margin.byClinician
        : margin.byAccountManager
  const shown = all ? rows : rows.slice(0, SHOWN_ROWS)

  return (
    <Card
      title="Margin"
      actions={
        <Switch
          label="Margin by"
          value={view}
          options={MARGIN_VIEWS}
          onChange={(v) => {
            setView(v)
            setAll(false)
          }}
        />
      }
    >
      {rows.length === 0 ? (
        <EmptyState>No approved time in this period yet.</EmptyState>
      ) : (
        <>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>{MARGIN_VIEWS.find((v) => v.value === view)?.label}</th>
                  <th className="num">Billed</th>
                  <th className="num">Pay</th>
                  <th className="num">Margin</th>
                  <th className="num">%</th>
                  <th>Trend</th>
                </tr>
              </thead>
              <tbody>
                {shown.map((r) => {
                  const to = marginLink(view, r)
                  return (
                    <tr key={r.id ?? r.name}>
                      <td>{to ? <Link to={to}>{r.name}</Link> : r.name}</td>
                      <td className="num">{formatMoneyWhole(r.billedAmount)}</td>
                      <td className="num">{formatMoneyWhole(r.payAmount)}</td>
                      <td className="num">{formatMoneyWhole(r.marginAmount)}</td>
                      <td className="num">
                        {r.marginPercent === null || r.marginPercent === undefined
                          ? '-'
                          : `${r.marginPercent.toFixed(1)}%`}
                      </td>
                      <td>
                        <Sparkline
                          values={r.weeklyMargin}
                          label={`${r.name}: margin per week, ${formatMoney(Math.min(...r.weeklyMargin))} to ${formatMoney(Math.max(...r.weeklyMargin))}`}
                        />
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
          {rows.length > SHOWN_ROWS && (
            <p>
              <Button variant="quiet" onClick={() => setAll(!all)}>
                {all ? 'Show fewer' : `Show all ${rows.length}`}
              </Button>
            </p>
          )}
        </>
      )}
    </Card>
  )
}

// ---- cash forecast ---------------------------------------------------------------------------------------------------------

const CASH_SERIES: ChartSeries[] = [
  { key: 'collected', label: 'Collected', color: 'var(--color-chart-call)' },
  { key: 'open', label: 'Open invoices', color: 'var(--color-chart-regular)' },
  { key: 'approved', label: 'Approved, not invoiced', color: 'var(--color-chart-ot)' },
  { key: 'submitted', label: 'Submitted (weighted)', color: 'var(--color-chart-dt)' },
]

const CASH_LABELS = [
  '61-90 days ago',
  '31-60 days ago',
  'Last 30 days',
  'Next 30 days',
  '31-60 days',
  '61-90 days',
]

export function CashForecastCard({ cash }: { cash: CashForecast }) {
  const future = cash.buckets.filter((b) => b.startDay > 0)
  const running = future.reduce<number[]>(
    (acc, b) => [...acc, sumMoney([acc.at(-1) ?? 0, expectedIn(b)])],
    [],
  )
  const collected = cash.buckets
    .filter((b) => b.startDay < 0)
    .reduce((t, b) => sumMoney([t, b.collected]), 0)

  return (
    <Card title="Cash forecast">
      <StackedBars
        name="Cash collected and expected"
        series={CASH_SERIES}
        data={cash.buckets.map((b, i) => ({
          label: CASH_LABELS[i] ?? `${b.startDay} to ${b.endDay}`,
          values: {
            collected: b.collected,
            open: b.openInvoices,
            approved: b.approvedNotInvoiced,
            submitted: b.submittedWeighted,
          },
        }))}
        formatValue={formatMoney}
        formatAxis={formatCompactMoney}
      />
      <ul className="pipeline">
        <li>
          <span>Collected, last 90 days</span>
          <b className="mono">{formatMoneyWhole(collected)}</b>
          <span />
        </li>
        {running.map((total, i) => (
          <li key={i}>
            <span>Expected within {(i + 1) * 30} days</span>
            <b className="mono">{formatMoneyWhole(total)}</b>
            <span />
          </li>
        ))}
      </ul>
      <p className="muted small">
        Open invoices count on their due date plus the days the facility usually pays late. Approved
        time is expected one invoice run and one payment term out. Submitted time is valued at the
        regular rate and weighted by the share of decided timesheets that were approved (
        {Math.round(cash.approvalRate * 100)}%).
      </p>
    </Card>
  )
}

// ---- DSO --------------------------------------------------------------------------------------------------------------------

export function DsoCard({ dso }: { dso: Dso }) {
  const { days, previousDays } = dso
  let note = 'Nothing invoiced in the last 90 days.'
  if (days !== null && days !== undefined) {
    if (previousDays === null || previousDays === undefined)
      note = 'No figure from 90 days ago to compare.'
    else {
      const change = Math.round((days - previousDays) * 10) / 10
      note =
        change === 0
          ? 'The same as 90 days ago.'
          : `${Math.abs(change).toFixed(1)} days ${change > 0 ? 'slower' : 'faster'} than 90 days ago (${previousDays.toFixed(1)}).`
    }
  }

  return (
    <Card title="Days sales outstanding">
      <dl className="kpis">
        <Kpi
          label="DSO, trailing 90 days"
          value={days === null || days === undefined ? '-' : `${days.toFixed(1)} days`}
          note={note}
        />
      </dl>
      <p className="muted small">
        What customers owe today divided by what was invoiced in the last 90 days, times 90. Each
        facility&apos;s own figure is in the facilities table.
      </p>
    </Card>
  )
}

// ---- revenue at risk ---------------------------------------------------------------------------------------------------------

const RISK: Record<
  ReportRiskStageName,
  { label: string; to: string; estimate: boolean } | undefined
> = {
  Unknown: undefined,
  DraftPastWeekEnd: {
    label: 'Draft past week end',
    to: '/timesheets?status=Draft',
    estimate: true,
  },
  SubmittedOverTwoDays: {
    label: 'Submitted over 2 days',
    to: '/timesheets?status=Submitted',
    estimate: true,
  },
  Rejected: { label: 'Rejected', to: '/timesheets?status=Rejected', estimate: true },
  ApprovedNotInvoiced: {
    label: 'Approved, not invoiced',
    to: '/timesheets?status=Approved',
    estimate: false,
  },
  Overdue: { label: 'Overdue invoices', to: '/invoices?tab=open', estimate: false },
}

export function RevenueAtRiskCard({ risk }: { risk: RevenueAtRisk }) {
  const approvers = risk.waitingOnApproversCount
  return (
    <Card title="Revenue at risk">
      <p className="risk-headline">
        {risk.waitingOnApproversAmount > 0
          ? `${formatMoneyWhole(risk.waitingOnApproversAmount)} waiting on ${approvers} ${approvers === 1 ? 'approver' : 'approvers'}`
          : 'Nothing is waiting on approvers.'}
      </p>
      <ul className="pipeline">
        {risk.stages.map((s) => {
          const info = RISK[s.stage]
          if (!info) return null
          return (
            <li key={s.stage}>
              <span>
                <Link to={info.to}>{info.label}</Link>
                {info.estimate && <span className="muted small"> (estimate)</span>}
              </span>
              <b className="mono">{s.count}</b>
              <span className="mono muted">{formatMoneyWhole(s.amount)}</span>
            </li>
          )
        })}
      </ul>
      <p className="muted small">
        Timesheets that are not approved yet are valued at their regular bill rate, so the real
        amount is at least this much.
      </p>
    </Card>
  )
}

// ---- cycle time --------------------------------------------------------------------------------------------------------------

const CYCLE: Record<ReportCycleStepName, { label: string; color: string } | undefined> = {
  Unknown: undefined,
  ShiftEndToSubmitted: { label: 'Shift end to submitted', color: 'var(--color-chart-regular)' },
  SubmittedToApproved: { label: 'Submitted to approved', color: 'var(--color-chart-ot)' },
  ApprovedToInvoiced: { label: 'Approved to invoiced', color: 'var(--color-chart-dt)' },
  InvoicedToPaid: { label: 'Invoiced to paid', color: 'var(--color-chart-call)' },
}

const days = (value: number | null | undefined) =>
  value === null || value === undefined ? '-' : `${value.toFixed(1)} d`

export function CycleTimeCard({ cycle }: { cycle: CycleTime }) {
  const steps = cycle.steps.filter((s): s is ReportCycleStep => CYCLE[s.step] !== undefined)
  const trend = fillGaps(cycle.weekly.map((w) => w.medianDays))
  const total = steps.reduce((t, s) => t + (s.medianDays ?? 0), 0)

  return (
    <Card title="Cycle time">
      {steps.every((s) => s.samples === 0) ? (
        <EmptyState>Nothing has been approved in this period yet.</EmptyState>
      ) : (
        <>
          <SegmentedBar
            name="Median days at each step"
            format={days}
            segments={steps.map((s) => ({
              key: s.step,
              label: CYCLE[s.step]?.label ?? s.step,
              color: CYCLE[s.step]?.color ?? 'var(--color-chart-regular)',
              value: s.medianDays ?? 0,
            }))}
          />
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Step</th>
                  <th className="num">Median</th>
                  <th className="num">90th percentile</th>
                  <th className="num">Timesheets</th>
                </tr>
              </thead>
              <tbody>
                {steps.map((s) => (
                  <tr key={s.step}>
                    <td>{CYCLE[s.step]?.label}</td>
                    <td className="num">{days(s.medianDays)}</td>
                    <td className="num">{days(s.p90Days)}</td>
                    <td className="num">{s.samples}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="muted small">
            Shift end to cash takes about {total.toFixed(1)} days at the median.
            {trend.length > 1 && (
              <>
                {' '}
                Shift end to approval by week:{' '}
                <Sparkline
                  values={trend}
                  label={`Median days from shift end to approval, by week: ${Math.min(...trend).toFixed(1)} to ${Math.max(...trend).toFixed(1)}`}
                />
              </>
            )}
          </p>
        </>
      )}
    </Card>
  )
}

// ---- overtime exposure -------------------------------------------------------------------------------------------------------

const LEAK: Record<ReportOvertimeLeak, string> = {
  Unknown: 'Unknown',
  NoBillRate: 'Overtime is paid but has no bill rate',
  BillMultiplierBelowPay: 'Bill multiplier is below the pay multiplier',
}

/** `4.5 h`, `1 h`: hours without trailing zeros. */
const hoursText = (minutes: number) => `${Number((minutes / 60).toFixed(2))} h`

export function OvertimeCard({ exposure }: { exposure: OvertimeExposure }) {
  const [view, setView] = useState<'facility' | 'clinician'>('facility')
  const rows: ReportOvertimeRow[] = view === 'facility' ? exposure.byFacility : exposure.byClinician
  const leaks = exposure.byFacility.filter((f) => f.leaks.length > 0)

  return (
    <Card
      title="Overtime exposure"
      actions={
        <Switch
          label="Overtime by"
          value={view}
          options={[
            { value: 'facility', label: 'Facility' },
            { value: 'clinician', label: 'Clinician' },
          ]}
          onChange={setView}
        />
      }
    >
      {leaks.length > 0 && (
        <ul className="list leaks" aria-label="Margin leaks">
          {leaks.map((f) => (
            <li key={f.id}>
              <b>{f.name}</b>: {f.leaks.map((l) => LEAK[l]).join('; ')}
            </li>
          ))}
        </ul>
      )}
      {rows.length === 0 ? (
        <EmptyState>No overtime or double time in this period.</EmptyState>
      ) : (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>{view === 'facility' ? 'Facility' : 'Clinician'}</th>
                <th className="num">Premium share</th>
                <th className="num">Overtime</th>
                <th className="num">Double time</th>
              </tr>
            </thead>
            <tbody>
              {rows.map((r) => (
                <tr key={r.id}>
                  <td>{r.name}</td>
                  <td className="num">
                    {formatPercent(r.overtimeMinutes + r.doubleTimeMinutes, r.totalMinutes)}
                  </td>
                  <td className="num">{hoursText(r.overtimeMinutes)}</td>
                  <td className="num">{hoursText(r.doubleTimeMinutes)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </Card>
  )
}

// ---- assignment runway -------------------------------------------------------------------------------------------------------

export function RunwayCard({ runway }: { runway: ReportSummary['runway'] }) {
  const [within, setWithin] = useState<'30' | '60'>('30')
  const rows = runway.filter((r) => r.daysLeft <= Number(within))
  const atStake = rows.every((r) => r.revenueAtStake !== null && r.revenueAtStake !== undefined)
    ? sumMoney(rows.map((r) => r.revenueAtStake ?? 0))
    : null

  return (
    <Card
      title="Assignment runway"
      actions={
        <Switch
          label="Ending within"
          value={within}
          options={[
            { value: '30', label: '30 days' },
            { value: '60', label: '60 days' },
          ]}
          onChange={setWithin}
        />
      }
    >
      {rows.length === 0 ? (
        <EmptyState>No assignments end in the next {within} days.</EmptyState>
      ) : (
        <>
          <p className="muted small">
            {rows.length} {rows.length === 1 ? 'assignment ends' : 'assignments end'}
            {atStake !== null && ` with ${formatMoneyWhole(atStake)} of billing at stake`}.
          </p>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Clinician</th>
                  <th>Facility</th>
                  <th>Ends</th>
                  <th className="num">Per week</th>
                  <th className="num">At stake</th>
                  <th>Imported from</th>
                  <th>
                    <span className="skip">Action</span>
                  </th>
                </tr>
              </thead>
              <tbody>
                {rows.map((r) => (
                  <tr key={r.assignmentId}>
                    <td>{r.clinicianName}</td>
                    <td>{r.facilityName}</td>
                    <td>
                      {formatDate(r.endDate)}
                      <div className="muted small">
                        {r.daysLeft === 0
                          ? 'today'
                          : `in ${r.daysLeft} ${r.daysLeft === 1 ? 'day' : 'days'}`}
                      </div>
                    </td>
                    <td className="num">{formatMoneyWhole(r.weeklyBilled)}</td>
                    <td className="num">{formatMoneyWhole(r.revenueAtStake)}</td>
                    <td>
                      {r.externalSource
                        ? `${r.externalSource} ${r.externalReference ?? ''}`.trim()
                        : '-'}
                    </td>
                    <td>
                      <Link to={`/assignments?select=${r.assignmentId}`}>
                        Extend<span className="skip"> {r.clinicianName}</span>
                      </Link>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </Card>
  )
}

// ---- credentials and flags -----------------------------------------------------------------------------------------------------

export function CredentialsCard({ credentials }: { credentials: Credentials }) {
  return (
    <Card title="Credentials expiring">
      {credentials.count === 0 ? (
        <EmptyState>Nothing expires in the next 30 days.</EmptyState>
      ) : (
        <>
          <p>
            <Link to="/credentials">
              {credentials.count} {credentials.count === 1 ? 'credential' : 'credentials'}
            </Link>{' '}
            expire within 30 days
            {credentials.expiredCount > 0 && `, ${credentials.expiredCount} already expired`}.
          </p>
          <ul className="list">
            {credentials.items.map((c, i) => (
              <li key={`${c.clinicianId}-${c.credentialType}-${i}`}>
                {c.clinicianName}: {c.credentialType},{' '}
                {c.daysLeft < 0
                  ? `expired ${formatDate(c.expiresDate)}`
                  : `expires ${formatDate(c.expiresDate)} (${c.daysLeft} ${c.daysLeft === 1 ? 'day' : 'days'})`}
              </li>
            ))}
          </ul>
        </>
      )}
    </Card>
  )
}

export function FlagsCard({ flags }: { flags: ReportSummary['flags'] }) {
  return (
    <Card title="Open flags">
      {flags.length === 0 ? (
        <EmptyState>No open flags.</EmptyState>
      ) : (
        <ul className="list">
          {flags.map((f) => (
            <li key={f.kind}>
              <Link to="/timesheets?flagged=1">{humanize(f.kind)}</Link>{' '}
              <FlagBadge count={f.count} severity={f.severity} />
            </li>
          ))}
        </ul>
      )}
    </Card>
  )
}
