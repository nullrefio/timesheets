import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import {
  useCreatePayrollBatch,
  useDeletePayrollBatch,
  useDownloadPayrollCsv,
  usePayrollBatch,
  usePayrollBatchLines,
  usePayrollBatches,
  useRebuildPayrollBatch,
} from '../lib/queries'
import { useAuth } from '../auth/auth'
import { saveBlob } from '../lib/download'
import {
  addDays,
  formatDate,
  formatHours,
  formatMoney,
  formatUnits,
  humanize,
  todayIso,
} from '../lib/format'
import type { PayrollBatchListItem } from '../lib/api'
import { usePaging } from '../lib/paging'
import { Pager } from '../components/Pager'
import { StatusBadge } from '../components/StatusBadge'
import { SegmentedBar } from '../components/charts'
import {
  PageHeader,
  Button,
  Card,
  ConfirmDialog,
  EmptyState,
  ErrorState,
  Field,
  Spinner,
} from '../components/ui'
import { SkeletonCards, SkeletonDetail } from '../components/Skeletons'
import { PayrollExportDialog } from '../components/PayrollExportDialog'

const BATCH_SORTS = [
  { value: '', label: 'Newest period first' },
  { value: 'periodStart', label: 'Oldest period first' },
  { value: 'payDate,desc', label: 'Latest pay date first' },
  { value: 'status', label: 'Status' },
]

export function PayrollList() {
  const { can } = useAuth()
  const paging = usePaging()
  const batches = usePayrollBatches(paging.query)
  const create = useCreatePayrollBatch()
  const navigate = useNavigate()
  const [start, setStart] = useState(addDays(todayIso(), -13))
  const [end, setEnd] = useState(todayIso())
  const [payDate, setPayDate] = useState('')

  function submit(event: FormEvent) {
    event.preventDefault()
    create.mutate(
      { periodStart: start, periodEnd: end, payDate: payDate || null },
      { onSuccess: (b) => navigate(`/payroll/${b.payrollBatchId}`) },
    )
  }

  return (
    <div className="stack">
      <PageHeader title="Payroll" />
      {can('PayrollManage') && (
        <Card title="New batch">
          <form className="stack" onSubmit={submit}>
            <div className="form-grid">
              <Field label="Period start">
                {(id) => (
                  <input
                    id={id}
                    type="date"
                    required
                    value={start}
                    onChange={(e) => setStart(e.target.value)}
                  />
                )}
              </Field>
              <Field label="Period end">
                {(id) => (
                  <input
                    id={id}
                    type="date"
                    required
                    value={end}
                    onChange={(e) => setEnd(e.target.value)}
                  />
                )}
              </Field>
              <Field label="Pay date (optional)">
                {(id) => (
                  <input
                    id={id}
                    type="date"
                    value={payDate}
                    onChange={(e) => setPayDate(e.target.value)}
                  />
                )}
              </Field>
            </div>
            {create.isError && <ErrorState error={create.error} />}
            <div className="row row-end">
              <Button type="submit" variant="primary" busy={create.isPending}>
                Build draft batch
              </Button>
            </div>
          </form>
        </Card>
      )}
      {batches.isPending && <SkeletonCards label="Loading payroll batches..." />}
      {batches.isError && <ErrorState error={batches.error} retry={() => void batches.refetch()} />}
      {batches.data &&
        (batches.data.items.length === 0 ? (
          <Card>
            <EmptyState>No payroll batches yet.</EmptyState>
          </Card>
        ) : (
          <>
            <div className="filters">
              <Field label="Sort by" inline>
                {(id) => (
                  <select
                    id={id}
                    value={paging.order ?? ''}
                    onChange={(e) => paging.setOrder(e.target.value)}
                  >
                    {BATCH_SORTS.filter(
                      (s) =>
                        s.value === '' ||
                        batches.data.sortableFields.includes(s.value.split(',')[0]),
                    ).map((s) => (
                      <option key={s.value} value={s.value}>
                        {s.label}
                      </option>
                    ))}
                  </select>
                )}
              </Field>
            </div>
            <ul className="cards-grid list-plain" aria-label="Payroll batches">
              {batches.data.items.map((b) => (
                <li key={b.payrollBatchId}>
                  <BatchCard batch={b} />
                </li>
              ))}
            </ul>
            <Pager page={batches.data} onPage={paging.setPage} onSize={paging.setSize} />
          </>
        ))}
    </div>
  )
}

/** One pay period: what it totals, how many hours and lines, who it pays (W-2 or 1099), and the export if there is one. */
function BatchCard({ batch: b }: { batch: PayrollBatchListItem }) {
  const csv = useDownloadPayrollCsv()
  const hours = formatHours(b.totalMinutes).replace(/\.00$/, '')
  const period = `${formatDate(b.periodStart)} to ${formatDate(b.periodEnd)}`
  return (
    <article className="pcard" aria-label={`Payroll batch ${period}`}>
      <header className="pcard-head">
        <Link to={`/payroll/${b.payrollBatchId}`} className="pcard-period">
          {period}
        </Link>
        <StatusBadge status={b.status} />
      </header>
      <p className="muted small">
        {b.payDate ? `Pay date ${formatDate(b.payDate)}` : 'No pay date set'}
      </p>
      <p className="pcard-gross mono">{formatMoney(b.totalAmount)}</p>
      <dl className="pcard-facts">
        <div>
          <dt>Hours</dt>
          <dd className="mono">{hours}</dd>
        </div>
        <div>
          <dt>Lines</dt>
          <dd className="mono">{b.lineCount}</dd>
        </div>
        <div>
          <dt>Clinicians</dt>
          <dd className="mono">{b.clinicianCount}</dd>
        </div>
      </dl>
      <SegmentedBar
        name={`Pay split, ${period}`}
        format={formatMoney}
        segments={[
          {
            key: 'w2',
            label: `W-2 ${formatMoney(b.w2Amount)}`,
            color: 'var(--color-chart-regular)',
            value: b.w2Amount,
          },
          {
            key: '1099',
            label: `1099 ${formatMoney(b.contractor1099Amount)}`,
            color: 'var(--color-chart-ot)',
            value: b.contractor1099Amount,
          },
        ]}
      />
      {csv.isError && <ErrorState error={csv.error} />}
      <div className="row row-between pcard-actions">
        <Link to={`/payroll/${b.payrollBatchId}`}>Open batch</Link>
        {b.status === 'Exported' && (
          <Button
            size="sm"
            busy={csv.isPending}
            aria-label={`Download CSV for ${period}`}
            onClick={() =>
              csv.mutate(
                { id: b.payrollBatchId },
                {
                  onSuccess: (blob) => saveBlob(blob, b.exportFileName ?? 'payroll.csv'),
                },
              )
            }
          >
            Download CSV
          </Button>
        )}
      </div>
    </article>
  )
}

export function PayrollDetail() {
  const { id = '' } = useParams()
  const { can } = useAuth()
  const navigate = useNavigate()
  const batch = usePayrollBatch(id)
  const paging = usePaging()
  const lines = usePayrollBatchLines(id, paging.query)
  const rebuild = useRebuildPayrollBatch()
  const remove = useDeletePayrollBatch()
  const [pending, setPending] = useState<'export' | 'delete' | null>(null)
  const manage = can('PayrollManage')

  if (batch.isPending) return <SkeletonDetail label="Loading batch..." />
  if (batch.isError) return <ErrorState error={batch.error} retry={() => void batch.refetch()} />
  const b = batch.data
  const error = [rebuild, remove].map((m) => m.error).find(Boolean)

  return (
    <div className="stack">
      <div className="row row-between">
        <h1>
          {formatDate(b.periodStart)} to {formatDate(b.periodEnd)}
        </h1>
        <StatusBadge status={b.status} />
      </div>
      <p className="muted">
        {b.clinicianCount} clinicians, gross {formatMoney(b.totalAmount)}. Gross amounts only: tax
        and payment are handled by the payroll provider.
      </p>
      {error != null && <ErrorState error={error} />}
      <div className="row row-end">
        {manage && b.status === 'Draft' && (
          <>
            <Button busy={rebuild.isPending} onClick={() => rebuild.mutate(id)}>
              Rebuild
            </Button>
            <Button variant="primary" onClick={() => setPending('export')}>
              Export
            </Button>
            <Button variant="danger" onClick={() => setPending('delete')}>
              Delete draft
            </Button>
          </>
        )}
        {b.status === 'Exported' && (
          <Button variant="primary" onClick={() => setPending('export')}>
            Download
          </Button>
        )}
      </div>
      <Card title="Lines">
        {lines.isPending && <Spinner label="Loading lines" />}
        {lines.isError && <ErrorState error={lines.error} retry={() => void lines.refetch()} />}
        {lines.data &&
          (lines.data.items.length === 0 ? (
            <EmptyState>No approved time in this period.</EmptyState>
          ) : (
            <>
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Clinician</th>
                      <th>Description</th>
                      <th>Rate</th>
                      <th className="num">Time</th>
                      <th className="num">Pay rate</th>
                      <th className="num">Amount</th>
                    </tr>
                  </thead>
                  <tbody>
                    {lines.data.items.map((l) => (
                      <tr key={l.payrollBatchLineId}>
                        <td>{l.clinicianName}</td>
                        <td>{l.description}</td>
                        <td>
                          {l.rateType ? humanize(l.rateType) : ''}
                          {l.nonTaxable && <span className="badge badge-info">Non-taxable</span>}
                        </td>
                        <td className="num">
                          {l.units > 0
                            ? formatUnits(l.units)
                            : l.minutes > 0
                              ? formatHours(l.minutes)
                              : ''}
                        </td>
                        <td className="num">{formatMoney(l.payRate)}</td>
                        <td className="num">{formatMoney(l.amount)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <Pager page={lines.data} onPage={paging.setPage} onSize={paging.setSize} />
            </>
          ))}
      </Card>
      <PayrollExportDialog
        batchId={id}
        isDraft={b.status === 'Draft'}
        open={pending === 'export'}
        onClose={() => setPending(null)}
      />
      <ConfirmDialog
        open={pending === 'delete'}
        title="Delete this draft batch?"
        consequence={<p>The draft is removed. Nothing has been exported.</p>}
        confirmLabel="Delete draft"
        danger
        busy={remove.isPending}
        onCancel={() => setPending(null)}
        onConfirm={() =>
          remove.mutate(id, {
            onSuccess: () => navigate('/payroll'),
            onSettled: () => setPending(null),
          })
        }
      />
    </div>
  )
}
