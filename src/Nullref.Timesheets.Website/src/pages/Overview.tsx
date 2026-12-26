import { Link, useSearchParams } from 'react-router-dom'
import { useReportSummary } from '../lib/queries'
import type { ReportAttention, ReportFacility, ReportSummary } from '../lib/api'
import {
  formatHours,
  formatMoney,
  formatMoneyWhole,
  formatPercent,
  formatShortDate,
  humanize,
  sumMoney,
  todayIso,
} from '../lib/format'
import { PERIODS, parsePeriod, weeksForPeriod } from '../lib/period'
import { Card, EmptyState, ErrorState, PageHeader } from '../components/ui'
import { SkeletonKpis } from '../components/Skeletons'
import { Kpi } from '../components/Kpi'
import {
  CashForecastCard,
  CredentialsCard,
  CycleTimeCard,
  DsoCard,
  FlagsCard,
  MarginCard,
  OvertimeCard,
  RevenueAtRiskCard,
  RunwayCard,
} from '../components/OverviewCards'
import { SegmentedBar, Sparkline, StackedBars } from '../components/charts'
import type { ChartSeries } from '../components/charts'
import { formatCompact, formatCompactMoney } from '../components/charts/scale'

const HOUR_SERIES: ChartSeries[] = [
  { key: 'regular', label: 'Regular', color: 'var(--color-chart-regular)' },
  { key: 'overtime', label: 'Overtime', color: 'var(--color-chart-ot)' },
  { key: 'doubleTime', label: 'Double time', color: 'var(--color-chart-dt)' },
  { key: 'onCall', label: 'On call / call back', color: 'var(--color-chart-call)' },
]

const STATUS_COLOR: Record<string, string> = {
  Draft: 'var(--color-status-draft)',
  Submitted: 'var(--color-status-submitted)',
  Rejected: 'var(--color-status-rejected)',
  Approved: 'var(--color-status-approved)',
  Invoiced: 'var(--color-status-invoiced)',
}

const sumOf = (values: (number | null | undefined)[]) => sumMoney(values.map((v) => v ?? 0))
const known = (values: (number | null | undefined)[]) =>
  values.every((v) => v !== null && v !== undefined)

/** The staff landing page: how the agency is doing over the chosen period, and what needs a person. */
export default function Overview() {
  const [params, setParams] = useSearchParams()
  const period = parsePeriod(params.get('period'))
  const weeks = weeksForPeriod(period, todayIso())
  const summary = useReportSummary(weeks)

  return (
    <div className="stack">
      <PageHeader
        title="Overview"
        subtitle={
          summary.data
            ? `${formatShortDate(summary.data.periodStart)} to ${formatShortDate(summary.data.periodEnd)}`
            : undefined
        }
        actions={
          <div className="seg" role="group" aria-label="Period">
            {PERIODS.map((p) => (
              <button
                key={p.value}
                type="button"
                className="seg-btn"
                aria-pressed={period === p.value}
                onClick={() =>
                  setParams(p.value === '12' ? {} : { period: p.value }, { replace: true })
                }
              >
                {p.label}
              </button>
            ))}
          </div>
        }
      />
      {summary.isPending && <SkeletonKpis chart label="Loading overview..." />}
      {summary.isError && <ErrorState error={summary.error} retry={() => void summary.refetch()} />}
      {summary.data && <OverviewBody data={summary.data} />}
    </div>
  )
}

function OverviewBody({ data }: { data: ReportSummary }) {
  const billed = known(data.weeks.map((w) => w.billedAmount))
    ? sumOf(data.weeks.map((w) => w.billedAmount))
    : null
  const pay = known(data.weeks.map((w) => w.payAmount))
    ? sumOf(data.weeks.map((w) => w.payAmount))
    : null
  const margin = billed !== null && pay !== null ? billed - pay : null
  const minutes = data.weeks.reduce(
    (t, w) =>
      t + w.regularMinutes + w.overtimeMinutes + w.doubleTimeMinutes + w.onCallCallBackMinutes,
    0,
  )
  const premium = data.weeks.reduce((t, w) => t + w.overtimeMinutes + w.doubleTimeMinutes, 0)
  const awaiting = data.statusTotals.find((s) => s.status === 'Submitted')?.count ?? 0
  const r = data.receivables
  const open = r
    ? sumOf([r.dueIn7.amount, r.dueIn8To30.amount, r.dueIn31To60.amount, r.overdue.amount])
    : null
  const openCount = r
    ? r.dueIn7.count + r.dueIn8To30.count + r.dueIn31To60.count + r.overdue.count
    : 0
  const hasBilled = data.weeks.some((w) => w.billedAmount !== null && w.billedAmount !== undefined)

  if (data.weeks.every((w) => w.timesheetCount === 0))
    return <EmptyState>No timesheets in this period yet.</EmptyState>

  return (
    <>
      <dl className="kpis" aria-label="Key figures">
        <Kpi
          label="Billed"
          value={formatMoneyWhole(billed)}
          note={`${data.weeks.length} weeks, approved time`}
        />
        <Kpi
          label="Gross margin"
          value={formatPercent(margin, billed)}
          note={margin === null ? undefined : `${formatMoneyWhole(margin)} over pay`}
        />
        <Kpi
          label="Hours"
          value={formatHours(minutes).replace(/\.00$/, '')}
          note={`${formatPercent(premium, minutes)} overtime`}
        />
        <Kpi
          label="Awaiting approval"
          value={<Link to="/approvals">{awaiting}</Link>}
          note="timesheets submitted"
        />
        <Kpi
          label="Open receivables"
          value={formatMoneyWhole(open)}
          note={r ? `${openCount} invoices, ${r.overdue.count} overdue` : undefined}
        />
      </dl>

      <div className="overview-grid">
        <Card title="Hours by week">
          <StackedBars
            name="Hours by week"
            series={HOUR_SERIES}
            data={data.weeks.map((w) => ({
              label: formatShortDate(w.weekStart),
              values: {
                regular: w.regularMinutes / 60,
                overtime: w.overtimeMinutes / 60,
                doubleTime: w.doubleTimeMinutes / 60,
                onCall: w.onCallCallBackMinutes / 60,
              },
            }))}
            formatValue={(v) => v.toFixed(1)}
            formatAxis={formatCompact}
            line={
              hasBilled
                ? {
                    label: 'Billed',
                    color: 'var(--color-text)',
                    values: data.weeks.map((w) => w.billedAmount ?? 0),
                    format: formatCompactMoney,
                  }
                : undefined
            }
          />
        </Card>

        <Card title="Pipeline">
          <SegmentedBar
            name="Timesheets by status"
            segments={data.statusTotals.map((s) => ({
              key: s.status,
              label: humanize(s.status),
              color: STATUS_COLOR[s.status] ?? 'var(--color-status-draft)',
              value: s.count,
            }))}
          />
          <ul className="pipeline">
            {data.statusTotals.map((s) => (
              <li key={s.status}>
                <span>{humanize(s.status)}</span>
                <b className="mono">{s.count}</b>
                <span className="mono muted">
                  {s.billedAmount ? formatMoney(s.billedAmount) : ''}
                </span>
              </li>
            ))}
          </ul>
        </Card>
      </div>

      <Card title="Facilities">
        <FacilityTable
          facilities={data.facilities}
          showDso={data.dso !== undefined && data.dso !== null}
        />
      </Card>

      {(data.cashForecast || data.revenueAtRisk) && (
        <div className="overview-grid overview-grid-even">
          {data.cashForecast && <CashForecastCard cash={data.cashForecast} />}
          {data.revenueAtRisk && <RevenueAtRiskCard risk={data.revenueAtRisk} />}
        </div>
      )}

      {data.margin && <MarginCard margin={data.margin} />}

      <div className="overview-grid overview-grid-even">
        <CycleTimeCard cycle={data.cycleTime} />
        {data.dso && <DsoCard dso={data.dso} />}
      </div>

      <OvertimeCard exposure={data.overtimeExposure} />
      <RunwayCard runway={data.runway} />

      <div className="overview-grid overview-grid-even">
        {data.credentialsExpiring && <CredentialsCard credentials={data.credentialsExpiring} />}
        <FlagsCard flags={data.flags} />
      </div>

      <div className="overview-grid overview-grid-even">
        <Card title="Needs attention">
          <Attention items={data.attention} />
        </Card>
        {data.payByWorkerType && (
          <Card title="Pay by worker type">
            <SegmentedBar
              name="Pay by worker type"
              format={formatMoney}
              segments={[
                {
                  key: 'w2',
                  label: `W-2 ${formatMoney(data.payByWorkerType.w2Amount)}`,
                  color: 'var(--color-chart-regular)',
                  value: data.payByWorkerType.w2Amount,
                },
                {
                  key: '1099',
                  label: `1099 contractor ${formatMoney(data.payByWorkerType.contractor1099Amount)}`,
                  color: 'var(--color-chart-ot)',
                  value: data.payByWorkerType.contractor1099Amount,
                },
              ]}
            />
          </Card>
        )}
      </div>
    </>
  )
}

function FacilityTable({
  facilities,
  showDso,
}: {
  facilities: ReportFacility[]
  showDso: boolean
}) {
  if (facilities.length === 0) return <EmptyState>No facilities yet.</EmptyState>
  return (
    <div className="table-wrap">
      <table>
        <thead>
          <tr>
            <th>Facility</th>
            <th className="num">Clinicians</th>
            <th className="num">Hours</th>
            <th className="num">Billed</th>
            <th>Trend</th>
            <th className="num">Awaiting</th>
            <th className="num">Receivable</th>
            {showDso && <th className="num">DSO</th>}
          </tr>
        </thead>
        <tbody>
          {facilities.map((f) => (
            <tr key={f.facilityId}>
              <td>
                <b>{f.name}</b>
                <div className="muted small">{[f.city, f.state].filter(Boolean).join(', ')}</div>
              </td>
              <td className="num">{f.activeClinicians}</td>
              <td className="num">{formatHours(f.minutes).replace(/\.00$/, '')}</td>
              <td className="num">{formatMoney(f.billedAmount)}</td>
              <td>
                {f.weeklyBilled && (
                  <Sparkline
                    values={f.weeklyBilled}
                    label={`${f.name}: billed per week, ${formatMoney(Math.min(...f.weeklyBilled))} to ${formatMoney(Math.max(...f.weeklyBilled))}`}
                  />
                )}
              </td>
              <td className="num">{f.submittedCount}</td>
              <td className="num">{formatMoney(f.receivableAmount)}</td>
              {showDso && (
                <td className="num">
                  {f.dsoDays === null || f.dsoDays === undefined
                    ? '-'
                    : `${f.dsoDays.toFixed(1)} d`}
                </td>
              )}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

function attentionLine(a: ReportAttention): { text: string; to: string } {
  switch (a.kind) {
    case 'RejectedTimesheets':
      return {
        text: `${a.count} rejected ${a.count === 1 ? 'timesheet' : 'timesheets'} not resubmitted`,
        to: '/timesheets',
      }
    case 'StaleSubmitted':
      return {
        text: `${a.count} ${a.count === 1 ? 'timesheet has' : 'timesheets have'} waited over 7 days for approval`,
        to: '/approvals',
      }
    case 'DraftInvoice':
      return {
        text: `Draft invoice for ${a.facilityName ?? 'a facility'}${a.amount !== null && a.amount !== undefined ? `, ${formatMoney(a.amount)}` : ''}`,
        to: a.invoiceId ? `/invoices/${a.invoiceId}` : '/invoices',
      }
    case 'PendingCorrections':
      return {
        text: `${a.count} ${a.count === 1 ? 'correction' : 'corrections'} waiting for a decision`,
        to: '/timesheets',
      }
    default:
      return { text: humanize(a.kind), to: '/timesheets' }
  }
}

function Attention({ items }: { items: ReportAttention[] }) {
  if (items.length === 0) return <EmptyState>Nothing needs attention.</EmptyState>
  return (
    <ul className="list attention">
      {items.map((a, i) => {
        const line = attentionLine(a)
        return (
          <li key={`${a.kind}-${a.invoiceId ?? i}`}>
            <Link to={line.to}>{line.text}</Link>
          </li>
        )
      })}
    </ul>
  )
}
