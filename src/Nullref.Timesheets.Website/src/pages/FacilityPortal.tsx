import { useState } from 'react'
import { Link } from 'react-router-dom'
import type { PortalClinician, PortalInvoice, PortalListFilter } from '../lib/api'
import {
  useFacilityPortal,
  usePortalClinicians,
  usePortalOpenInvoices,
  usePortalPaidInvoices,
  usePortalUnits,
  usePortalWeeks,
} from '../lib/queries'
import { usePaging } from '../lib/paging'
import type { Paging } from '../lib/paging'
import { formatDate, formatHours, formatMoney, formatWeek } from '../lib/format'
import { Card, EmptyState, ErrorState, PageHeader } from '../components/ui'
import { Pager } from '../components/Pager'
import { SkeletonRows } from '../components/Skeletons'

const addDays = (iso: string, days: number) => {
  const d = new Date(`${iso}T00:00:00Z`)
  d.setUTCDate(d.getUTCDate() + days)
  return d.toISOString().slice(0, 10)
}

const STANDING: Record<PortalClinician['credentialStatus'], string> = {
  Valid: 'Credentials in order',
  Expiring: 'Expiring soon',
  Attention: 'Needs attention',
  Unknown: 'Unknown',
}

/** The facility's home: what it spent, what it owes, who is working there and whether they are cleared to. */
export default function FacilityPortal() {
  const [facilityId, setFacilityId] = useState<string | undefined>()
  const portal = useFacilityPortal(facilityId)
  const data = portal.data
  return (
    <div className="stack">
      <PageHeader
        title="Facility home"
        subtitle="Spend, invoices, clinicians and approvals for your facility."
        actions={
          data && data.facilities.length > 1 ? (
            <label>
              Facility{' '}
              <select
                value={facilityId ?? ''}
                onChange={(e) => setFacilityId(e.target.value || undefined)}
              >
                <option value="">All facilities</option>
                {data.facilities.map((f) => (
                  <option key={f.facilityId} value={f.facilityId}>
                    {f.name}
                  </option>
                ))}
              </select>
            </label>
          ) : undefined
        }
      />
      {portal.isPending && <SkeletonRows label="Loading your facility..." />}
      {portal.isError && <ErrorState error={portal.error} retry={() => void portal.refetch()} />}
      {data && (
        <>
          <dl className="kpis" aria-label="Facility summary">
            <div className="kpi">
              <dt>Spend, last 12 weeks</dt>
              <dd className="kpi-value">{formatMoney(data.totalSpend)}</dd>
              <dd className="kpi-note">Approved and invoiced time</dd>
            </div>
            <div className="kpi">
              <dt>Open balance</dt>
              <dd className="kpi-value">{formatMoney(data.openBalance)}</dd>
              <dd className="kpi-note">
                {data.openInvoiceCount} open invoice{data.openInvoiceCount === 1 ? '' : 's'}
              </dd>
            </div>
            <div className="kpi">
              <dt>Awaiting your approval</dt>
              <dd className="kpi-value">{data.awaitingApproval}</dd>
              <dd className="kpi-note">
                {data.oldestWaitingDays != null
                  ? `Oldest has waited ${data.oldestWaitingDays} day${data.oldestWaitingDays === 1 ? '' : 's'}`
                  : 'Nothing is waiting'}
                {data.awaitingApproval > 0 && (
                  <>
                    {' '}
                    <Link to="/approvals">Review</Link>
                  </>
                )}
              </dd>
            </div>
          </dl>

          <WeeksCard facilityId={facilityId} />
          <UnitsCard facilityId={facilityId} />
          <OpenInvoicesCard facilityId={facilityId} />
          <PaidInvoicesCard facilityId={facilityId} />
          <CliniciansCard facilityId={facilityId} />
        </>
      )}
    </div>
  )
}

/** The paging of one grid: its own page, size and (facility) filter. Changing the facility goes back to page 1 because the card remounts. */
function useGrid(
  scope: string,
  facilityId: string | undefined,
): { paging: Paging; filter: PortalListFilter } {
  const paging = usePaging(scope)
  return { paging, filter: { ...paging.query, FacilityId: facilityId } }
}

/** What every grid card shows while it loads or fails, so each card reads the same way. */
function GridState({
  label,
  query,
}: {
  label: string
  query: { isPending: boolean; isError: boolean; error: unknown; refetch: () => unknown }
}) {
  return (
    <>
      {query.isPending && <SkeletonRows rows={3} label={label} />}
      {query.isError && <ErrorState error={query.error} retry={() => void query.refetch()} />}
    </>
  )
}

function WeeksCard({ facilityId }: { facilityId: string | undefined }) {
  const { paging, filter } = useGrid('weeks', facilityId)
  const weeks = usePortalWeeks(filter)
  return (
    <Card title="Spend by week">
      <GridState label="Loading spend by week..." query={weeks} />
      {weeks.data && (
        <>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Week</th>
                  <th className="num">Billed</th>
                </tr>
              </thead>
              <tbody>
                {weeks.data.items.map((w) => (
                  <tr key={w.weekStart}>
                    <td>{formatWeek(w.weekStart, addDays(w.weekStart, 6))}</td>
                    <td className="num">{formatMoney(w.amount)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <Pager page={weeks.data} onPage={paging.setPage} onSize={paging.setSize} />
        </>
      )}
    </Card>
  )
}

function UnitsCard({ facilityId }: { facilityId: string | undefined }) {
  const { paging, filter } = useGrid('units', facilityId)
  const units = usePortalUnits(filter)
  return (
    <Card title="Spend by unit">
      <GridState label="Loading spend by unit..." query={units} />
      {units.data &&
        (units.data.totalItems === 0 ? (
          <EmptyState>No approved time in the last 12 weeks</EmptyState>
        ) : (
          <>
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Unit</th>
                    <th className="num">Hours</th>
                    <th className="num">Billed</th>
                  </tr>
                </thead>
                <tbody>
                  {units.data.items.map((u) => (
                    <tr key={u.unit}>
                      <td>{u.unit}</td>
                      <td className="num">{formatHours(u.minutes)}</td>
                      <td className="num">{formatMoney(u.amount)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pager page={units.data} onPage={paging.setPage} onSize={paging.setSize} />
          </>
        ))}
    </Card>
  )
}

function OpenInvoicesCard({ facilityId }: { facilityId: string | undefined }) {
  const { paging, filter } = useGrid('open', facilityId)
  const invoices = usePortalOpenInvoices(filter)
  return (
    <Card title="Open invoices">
      <GridState label="Loading open invoices..." query={invoices} />
      {invoices.data && (
        <>
          <InvoiceTable rows={invoices.data.items} empty="Nothing is owed" action="Pay" />
          <Pager page={invoices.data} onPage={paging.setPage} onSize={paging.setSize} />
        </>
      )}
    </Card>
  )
}

function PaidInvoicesCard({ facilityId }: { facilityId: string | undefined }) {
  const { paging, filter } = useGrid('paid', facilityId)
  const invoices = usePortalPaidInvoices(filter)
  return (
    <Card title="Recently paid">
      <GridState label="Loading paid invoices..." query={invoices} />
      {invoices.data && (
        <>
          <InvoiceTable rows={invoices.data.items} empty="No paid invoices yet" action="View" />
          <Pager page={invoices.data} onPage={paging.setPage} onSize={paging.setSize} />
        </>
      )}
    </Card>
  )
}

function CliniciansCard({ facilityId }: { facilityId: string | undefined }) {
  const { paging, filter } = useGrid('clinicians', facilityId)
  const clinicians = usePortalClinicians(filter)
  return (
    <Card title="Clinicians on assignment">
      <GridState label="Loading clinicians..." query={clinicians} />
      {clinicians.data &&
        (clinicians.data.totalItems === 0 ? (
          <EmptyState>No clinicians are on assignment today</EmptyState>
        ) : (
          <>
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Clinician</th>
                    <th>Facility</th>
                    <th>Assignment ends</th>
                    <th>Credentials</th>
                  </tr>
                </thead>
                <tbody>
                  {clinicians.data.items.map((c) => (
                    <tr key={`${c.clinicianName}-${c.facilityName}`}>
                      <td>
                        {c.clinicianName}
                        {c.title ? <span className="muted"> {c.title}</span> : null}
                      </td>
                      <td>{c.facilityName}</td>
                      <td>{formatDate(c.assignmentEnd)}</td>
                      <td>
                        <span className={`badge badge-${c.credentialStatus.toLowerCase()}`}>
                          {STANDING[c.credentialStatus]}
                        </span>
                        {c.credentialDetail ? (
                          <span className="muted"> {c.credentialDetail}</span>
                        ) : null}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pager page={clinicians.data} onPage={paging.setPage} onSize={paging.setSize} />
          </>
        ))}
    </Card>
  )
}

function InvoiceTable({
  rows,
  empty,
  action,
}: {
  rows: PortalInvoice[]
  empty: string
  action: string
}) {
  if (rows.length === 0) return <EmptyState>{empty}</EmptyState>
  return (
    <div className="table-wrap">
      <table>
        <thead>
          <tr>
            <th>Invoice</th>
            <th>Facility</th>
            <th>Period</th>
            <th>Due</th>
            <th className="num">Total</th>
            <th className="num">Balance</th>
            <th />
          </tr>
        </thead>
        <tbody>
          {rows.map((i) => (
            <tr key={i.invoiceId}>
              <td>{i.invoiceNumber ?? 'Invoice'}</td>
              <td>{i.facilityName}</td>
              <td>
                {formatDate(i.periodStart)} to {formatDate(i.periodEnd)}
              </td>
              <td>
                {i.dueDate ? formatDate(i.dueDate) : '-'}
                {i.isOverdue ? <span className="badge badge-attention"> Overdue</span> : null}
              </td>
              <td className="num">{formatMoney(i.total)}</td>
              <td className="num">{formatMoney(i.balance)}</td>
              <td>
                <Link to={`/invoices/${i.invoiceId}`}>{action}</Link>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
