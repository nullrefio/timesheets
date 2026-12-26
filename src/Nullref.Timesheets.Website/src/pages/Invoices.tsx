import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import {
  useCreateInvoiceDraft,
  useDeleteInvoiceDraft,
  useDownloadInvoiceBackup,
  useDownloadInvoicePdf,
  useFacilities,
  useInvoice,
  useInvoicePdf,
  useInvoices,
  useDeleteInvoicePayment,
  useDownloadAccountingExport,
  useRebuildInvoice,
  useReportSummary,
  useSendInvoice,
  useVoidInvoice,
} from '../lib/queries'
import { useAuth } from '../auth/auth'
import type { AccountingFormat, Invoice, InvoiceListItem } from '../lib/api'
import {
  addDays,
  formatDate,
  formatHours,
  formatMoney,
  formatMoneyWhole,
  formatShortDate,
  formatUtc,
  humanize,
  todayIso,
} from '../lib/format'
import { saveBlob } from '../lib/download'
import {
  INVOICE_TABS,
  PAYMENT_METHODS,
  daysOverdue,
  tabStatus,
  totalOf,
  weekPairs,
} from '../lib/invoices'
import type { InvoiceTab } from '../lib/invoices'
import { usePaging } from '../lib/paging'
import { Pager } from '../components/Pager'
import { SearchBox } from '../components/SearchBox'
import { SortHeader } from '../components/SortHeader'
import { Kpi } from '../components/Kpi'
import { BarPairs, SegmentedBar } from '../components/charts'
import { formatCompactMoney } from '../components/charts/scale'
import { useToast } from '../components/toastContext'
import { StatusBadge } from '../components/StatusBadge'
import { IssueInvoiceDialog, RecordPaymentDialog } from '../components/InvoiceDialogs'
import { AuditPanel } from '../components/AuditTrail'
import { LineSourceDialog } from '../components/LineSourceDialog'
import { PdfPreview } from '../components/PdfPreview'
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
import { SkeletonDetail, SkeletonRows } from '../components/Skeletons'

const WEEKS_SHOWN = 12
const BILLED_SERIES = { key: 'billed', label: 'Billed', color: 'var(--color-chart-billed)' }
const PAY_SERIES = { key: 'pay', label: 'Pay', color: 'var(--color-chart-paid)' }

/** Billed, outstanding and overdue at a glance, billed against pay by week, and what is owed by when. */
function InvoiceInsights() {
  const summary = useReportSummary(WEEKS_SHOWN)
  // The table below is the page; if the roll-up is unavailable (no access, or an error) the page simply starts there.
  if (!summary.data) return null
  const data = summary.data
  const r = data.receivables
  const billed = data.weeks.every((w) => w.billedAmount != null)
    ? totalOf(data.weeks.map((w) => w.billedAmount))
    : null
  const pairs = weekPairs(data.weeks, formatShortDate)
  const open = r
    ? totalOf([r.dueIn7.amount, r.dueIn8To30.amount, r.dueIn31To60.amount, r.overdue.amount])
    : null
  const openCount = r
    ? r.dueIn7.count + r.dueIn8To30.count + r.dueIn31To60.count + r.overdue.count
    : 0

  return (
    <>
      <dl className="kpis" aria-label="Invoice figures">
        <Kpi
          label={`Billed, ${WEEKS_SHOWN} weeks`}
          value={formatMoneyWhole(billed)}
          note="approved time"
        />
        {r && (
          <>
            <Kpi
              label="Outstanding"
              value={formatMoneyWhole(open)}
              note={`${openCount} issued ${openCount === 1 ? 'invoice' : 'invoices'}`}
            />
            <Kpi
              label="Overdue"
              value={formatMoneyWhole(r.overdue.amount)}
              note={`${r.overdue.count} ${r.overdue.count === 1 ? 'invoice' : 'invoices'}`}
            />
            <Kpi
              label="Collected"
              value={formatMoneyWhole(r.collectedAmount)}
              note="payments received"
            />
          </>
        )}
      </dl>
      <div className="overview-grid">
        <Card title="Billed vs pay by week">
          {pairs ? (
            <BarPairs
              name="Billed and pay by week"
              data={pairs}
              a={BILLED_SERIES}
              b={PAY_SERIES}
              formatValue={formatMoney}
              formatAxis={formatCompactMoney}
            />
          ) : (
            <p className="muted">
              Pay and bill figures together need both pay-rate and bill-rate access.
            </p>
          )}
          {pairs && (
            <p className="muted small">The percentage above each pair is the gross margin.</p>
          )}
        </Card>
        {r && (
          <Card title="Receivables by due date">
            <SegmentedBar
              name="Open invoices by due date"
              format={formatMoney}
              segments={[
                {
                  key: 'd7',
                  label: `Due within 7 days (${r.dueIn7.count})`,
                  color: 'var(--color-chart-regular)',
                  value: r.dueIn7.amount,
                },
                {
                  key: 'd30',
                  label: `8 to 30 days (${r.dueIn8To30.count})`,
                  color: 'var(--color-chart-call)',
                  value: r.dueIn8To30.amount,
                },
                {
                  key: 'd60',
                  label: `31 to 60 days (${r.dueIn31To60.count})`,
                  color: 'var(--color-chart-ot)',
                  value: r.dueIn31To60.amount,
                },
                {
                  key: 'over',
                  label: `Overdue (${r.overdue.count})`,
                  color: 'var(--color-chart-dt)',
                  value: r.overdue.amount,
                },
              ]}
            />
          </Card>
        )}
      </div>
    </>
  )
}

type RowAction = { kind: 'issue' | 'payment'; invoice: InvoiceListItem }

export function InvoiceList() {
  const { can } = useAuth()
  const paging = usePaging()
  // The overview links here with a tab already chosen, e.g. ?tab=open for what is still owed.
  const [params] = useSearchParams()
  const [tab, setTab] = useState<InvoiceTab>(
    INVOICE_TABS.find((t) => t.value === params.get('tab'))?.value ?? 'all',
  )
  const invoices = useInvoices({ Status: tabStatus(tab), ...paging.query })
  const facilities = useFacilities()
  const create = useCreateInvoiceDraft()
  const pdf = useDownloadInvoicePdf()
  const navigate = useNavigate()
  const [facilityId, setFacilityId] = useState('')
  const [start, setStart] = useState(addDays(todayIso(), -13))
  const [end, setEnd] = useState(todayIso())
  const [action, setAction] = useState<RowAction | null>(null)
  const today = todayIso()
  const manage = can('InvoiceManage')

  function submit(event: FormEvent) {
    event.preventDefault()
    create.mutate(
      { facilityId, periodStart: start, periodEnd: end },
      { onSuccess: (inv) => navigate(`/invoices/${inv.invoiceId}`) },
    )
  }

  const rows = invoices.data?.items ?? []
  const sortHead = (field: string, label: string, numeric?: boolean) => (
    <SortHeader
      field={field}
      order={paging.order ?? invoices.data?.order}
      sortable={invoices.data?.sortableFields}
      onSort={paging.toggleSort}
      numeric={numeric}
    >
      {label}
    </SortHeader>
  )
  const rowError = pdf.error

  return (
    <div className="stack">
      <PageHeader title="Invoices" />
      <InvoiceInsights />
      {manage && (
        <Card title="New draft">
          <form className="stack" onSubmit={submit}>
            <div className="form-grid">
              <Field label="Facility">
                {(id) => (
                  <select
                    id={id}
                    required
                    value={facilityId}
                    onChange={(e) => setFacilityId(e.target.value)}
                  >
                    <option value="">Choose...</option>
                    {facilities.data?.map((f) => (
                      <option key={f.facilityId} value={f.facilityId}>
                        {f.name}
                      </option>
                    ))}
                  </select>
                )}
              </Field>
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
            </div>
            {create.isError && <ErrorState error={create.error} />}
            <div>
              <Button type="submit" variant="primary" busy={create.isPending}>
                Build draft
              </Button>
            </div>
          </form>
        </Card>
      )}
      {manage && <AccountingExport />}
      <Card>
        {invoices.isPending && <SkeletonRows label="Loading invoices..." />}
        {invoices.isError && (
          <ErrorState error={invoices.error} retry={() => void invoices.refetch()} />
        )}
        {rowError != null && <ErrorState error={rowError} />}
        {invoices.data && (
          <>
            <div className="filters filters-inline">
              <div className="seg inv-tabs" role="group" aria-label="Invoice status">
                {INVOICE_TABS.map((t) => (
                  <button
                    key={t.value}
                    type="button"
                    className="seg-btn"
                    aria-pressed={tab === t.value}
                    onClick={() => {
                      setTab(t.value)
                      paging.firstPage()
                    }}
                  >
                    {t.label}
                  </button>
                ))}
              </div>
              <SearchBox
                value={paging.search}
                onChange={paging.setSearch}
                placeholder="Number or facility"
                inline
              />
            </div>
            {rows.length === 0 ? (
              <EmptyState>
                {tab === 'all' && !paging.search ? 'No invoices yet.' : 'No invoices match.'}
              </EmptyState>
            ) : (
              <div className="table-wrap">
                <table className="table-wide">
                  <thead>
                    <tr>
                      {sortHead('invoiceNumber', 'Number')}
                      {sortHead('facilityName', 'Facility')}
                      {sortHead('periodStart', 'Period')}
                      {sortHead('dueDate', 'Due')}
                      {sortHead('status', 'Status')}
                      {sortHead('total', 'Total', true)}
                      {sortHead('paidAmount', 'Paid', true)}
                      <th>
                        <span className="sr-only">Actions</span>
                      </th>
                    </tr>
                  </thead>
                  <tbody>
                    {rows.map((i) => {
                      const late = daysOverdue(i, today)
                      return (
                        <tr key={i.invoiceId}>
                          <td>
                            <Link to={`/invoices/${i.invoiceId}`}>
                              {i.invoiceNumber ?? 'Draft'}
                            </Link>
                          </td>
                          <td>{i.facilityName}</td>
                          <td>
                            {formatDate(i.periodStart)} to {formatDate(i.periodEnd)}
                          </td>
                          <td>
                            {i.dueDate ? formatDate(i.dueDate) : ''}
                            {late > 0 && <span className="tag tag-late">{late} days late</span>}
                          </td>
                          <td>
                            <StatusBadge status={i.status} />
                          </td>
                          <td className="num">{formatMoney(i.total)}</td>
                          <td className="num">
                            {i.paidAmount > 0 ? formatMoney(i.paidAmount) : ''}
                            {i.status === 'Issued' && i.paidAmount > 0 && (
                              <span className="muted small"> ({formatMoney(i.amountDue)} due)</span>
                            )}
                          </td>
                          <td>
                            <div className="row-actions">
                              {manage && i.status === 'Draft' && (
                                <Button
                                  size="sm"
                                  onClick={() => setAction({ kind: 'issue', invoice: i })}
                                >
                                  Issue
                                </Button>
                              )}
                              {manage && i.status === 'Issued' && (
                                <Button
                                  size="sm"
                                  onClick={() => setAction({ kind: 'payment', invoice: i })}
                                >
                                  Record payment
                                </Button>
                              )}
                              {i.status !== 'Draft' && (
                                <Button
                                  size="sm"
                                  variant="quiet"
                                  aria-label={`Download PDF for ${i.invoiceNumber ?? 'invoice'}`}
                                  onClick={() =>
                                    pdf.mutate(i.invoiceId, {
                                      onSuccess: (blob) =>
                                        saveBlob(blob, `${i.invoiceNumber ?? 'invoice'}.pdf`),
                                    })
                                  }
                                >
                                  PDF
                                </Button>
                              )}
                            </div>
                          </td>
                        </tr>
                      )
                    })}
                  </tbody>
                </table>
              </div>
            )}
            <Pager page={invoices.data} onPage={paging.setPage} onSize={paging.setSize} />
          </>
        )}
      </Card>
      {action?.kind === 'issue' && (
        <IssueInvoiceDialog invoice={action.invoice} onClose={() => setAction(null)} />
      )}
      {action?.kind === 'payment' && (
        <RecordPaymentDialog
          key={action.invoice.invoiceId}
          invoice={action.invoice}
          onClose={() => setAction(null)}
        />
      )}
    </div>
  )
}

const FORMATS: { value: AccountingFormat; label: string; extension: string }[] = [
  { value: 'QuickBooksOnlineCsv', label: 'QuickBooks Online (CSV)', extension: 'csv' },
  { value: 'QuickBooksDesktopIif', label: 'QuickBooks Desktop (IIF)', extension: 'iif' },
]

/** The invoices issued in a date range as a file QuickBooks imports. */
function AccountingExport() {
  const download = useDownloadAccountingExport()
  const [from, setFrom] = useState(addDays(todayIso(), -30))
  const [to, setTo] = useState(todayIso())
  const [format, setFormat] = useState<AccountingFormat>('QuickBooksOnlineCsv')
  const extension = FORMATS.find((f) => f.value === format)?.extension ?? 'csv'

  function submit(event: FormEvent) {
    event.preventDefault()
    download.mutate(
      { from, to, format },
      { onSuccess: (blob) => saveBlob(blob, `invoices-${from}-to-${to}-quickbooks.${extension}`) },
    )
  }

  return (
    <Card title="Export to QuickBooks">
      <form className="stack" onSubmit={submit}>
        <p className="muted">
          Invoices issued in the range, as the file QuickBooks imports. Every line goes to one
          product, Staffing Services (expenses to Expenses, corrections to Adjustments). The Desktop
          file also carries each invoice&apos;s payments; QuickBooks Online&apos;s invoice import
          has invoices only.
        </p>
        <div className="form-grid">
          <Field label="Issued from">
            {(id) => (
              <input
                id={id}
                type="date"
                required
                value={from}
                onChange={(e) => setFrom(e.target.value)}
              />
            )}
          </Field>
          <Field label="Issued to">
            {(id) => (
              <input
                id={id}
                type="date"
                required
                value={to}
                onChange={(e) => setTo(e.target.value)}
              />
            )}
          </Field>
          <Field label="File">
            {(id) => (
              <select
                id={id}
                value={format}
                onChange={(e) => setFormat(e.target.value as AccountingFormat)}
              >
                {FORMATS.map((f) => (
                  <option key={f.value} value={f.value}>
                    {f.label}
                  </option>
                ))}
              </select>
            )}
          </Field>
        </div>
        {download.isError && <ErrorState error={download.error} />}
        <div>
          <Button type="submit" busy={download.isPending}>
            Download file
          </Button>
        </div>
      </form>
    </Card>
  )
}

type Pending = 'issue' | 'void' | 'delete' | 'payment' | { unpay: string } | null

export function InvoiceDetail() {
  const { id = '' } = useParams()
  const invoice = useInvoice(id)
  if (invoice.isPending) return <SkeletonDetail label="Loading invoice..." />
  if (invoice.isError)
    return <ErrorState error={invoice.error} retry={() => void invoice.refetch()} />
  return <InvoiceView invoice={invoice.data} />
}

function InvoiceView({ invoice }: { invoice: Invoice }) {
  const { can } = useAuth()
  const navigate = useNavigate()
  const id = invoice.invoiceId
  const rebuild = useRebuildInvoice()
  const voidInvoice = useVoidInvoice()
  const remove = useDeleteInvoiceDraft()
  const send = useSendInvoice()
  const unpay = useDeleteInvoicePayment()
  const toast = useToast()
  const [pending, setPending] = useState<Pending>(null)
  const [reason, setReason] = useState('')
  const [showPdf, setShowPdf] = useState(false)
  const [sourceLine, setSourceLine] = useState<string | null>(null)
  const pdf = useInvoicePdf(id, invoice.status, showPdf)
  const backup = useDownloadInvoiceBackup()
  const manage = can('InvoiceManage')
  const error = [rebuild, voidInvoice, remove, send, unpay].map((m) => m.error).find(Boolean)
  const close = { onSettled: () => setPending(null) }

  return (
    <div className="stack">
      <div className="row row-between">
        <h1>{invoice.invoiceNumber ?? 'Draft invoice'}</h1>
        <StatusBadge status={invoice.status} />
      </div>
      <p className="muted">
        {invoice.facilityName}, {formatDate(invoice.periodStart)} to {formatDate(invoice.periodEnd)}
        {invoice.dueDate ? `. Due ${formatDate(invoice.dueDate)}` : ''}
      </p>
      {invoice.voidReason && <p className="state state-error">Voided: {invoice.voidReason}</p>}
      {error != null && <ErrorState error={error} />}

      {manage && (
        <div className="row">
          {invoice.status === 'Draft' && (
            <>
              <Button busy={rebuild.isPending} onClick={() => rebuild.mutate(id)}>
                Rebuild from approved timesheets
              </Button>
              <Button variant="primary" onClick={() => setPending('issue')}>
                Issue
              </Button>
              <Button variant="danger" onClick={() => setPending('delete')}>
                Delete draft
              </Button>
            </>
          )}
          {invoice.status === 'Issued' && (
            <>
              <Button variant="primary" onClick={() => setPending('payment')}>
                Record payment
              </Button>
              <Button
                busy={send.isPending}
                onClick={() =>
                  send.mutate(id, {
                    onSuccess: () =>
                      toast.show(`Emailed ${invoice.invoiceNumber ?? 'the invoice'} again.`),
                  })
                }
              >
                {invoice.sentUtc ? 'Email again' : 'Email to billing contacts'}
              </Button>
              <Button variant="danger" onClick={() => setPending('void')}>
                Void
              </Button>
            </>
          )}
          <Button onClick={() => setShowPdf(!showPdf)} aria-expanded={showPdf}>
            {showPdf ? 'Hide PDF' : 'Preview PDF'}
          </Button>
          <Button
            busy={backup.isPending}
            onClick={() =>
              backup.mutate(id, {
                onSuccess: (blob) =>
                  saveBlob(blob, `${invoice.invoiceNumber ?? 'invoice'}-timesheet-backup.pdf`),
              })
            }
          >
            Download timesheet backup
          </Button>
        </div>
      )}

      {showPdf && (
        <Card title="PDF">
          {pdf.isPending && <Spinner />}
          {pdf.isError && <ErrorState error={pdf.error} />}
          {pdf.data && (
            <PdfPreview blob={pdf.data} title={`Invoice ${invoice.invoiceNumber ?? 'draft'}`} />
          )}
        </Card>
      )}

      {(invoice.status === 'Issued' || invoice.status === 'Paid') && (
        <Card title="Payments">
          <p>
            Paid {formatMoney(invoice.paidAmount)} of {formatMoney(invoice.total)}.{' '}
            <strong>Amount due {formatMoney(invoice.amountDue)}.</strong>
          </p>
          {invoice.status === 'Issued' && invoice.paymentUrl && (
            <p>
              <a href={invoice.paymentUrl} target="_blank" rel="noopener noreferrer">
                Pay online by card or bank transfer
              </a>
            </p>
          )}
          <p className="muted small">
            {invoice.sentUtc
              ? `Emailed to the billing contacts ${formatUtc(invoice.sentUtc)}.`
              : 'Not emailed to the billing contacts yet.'}
          </p>
          {invoice.payments.length === 0 ? (
            <EmptyState>No payments recorded.</EmptyState>
          ) : (
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Received</th>
                    <th>How</th>
                    <th>Reference</th>
                    <th>Recorded by</th>
                    <th className="num">Amount</th>
                    <th>
                      <span className="sr-only">Actions</span>
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {invoice.payments.map((p) => (
                    <tr key={p.invoicePaymentId}>
                      <td>{formatDate(p.receivedDate)}</td>
                      <td>
                        {PAYMENT_METHODS.find((m) => m.value === p.method)?.label ?? p.method}
                      </td>
                      <td>{p.reference ?? ''}</td>
                      <td>{p.recordedByName}</td>
                      <td className="num">{formatMoney(p.amount)}</td>
                      <td>
                        {manage && p.source === 'Manual' && (
                          <Button
                            size="sm"
                            variant="quiet"
                            aria-label={`Delete the ${formatMoney(p.amount)} payment`}
                            onClick={() => setPending({ unpay: p.invoicePaymentId })}
                          >
                            Delete
                          </Button>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </Card>
      )}

      <Card title="Lines">
        {invoice.lines.length === 0 ? (
          <EmptyState>No billable lines in this period.</EmptyState>
        ) : (
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Description</th>
                  <th>Rate</th>
                  <th className="num">Time</th>
                  <th className="num">Rate (USD)</th>
                  <th className="num">Amount</th>
                  <th>
                    <span className="sr-only">Source</span>
                  </th>
                </tr>
              </thead>
              <tbody>
                {invoice.lines.map((l) => (
                  <tr key={l.invoiceLineId}>
                    <td>{l.description}</td>
                    <td>{l.rateType ? humanize(l.rateType) : ''}</td>
                    <td className="num">
                      {l.units > 0 ? `${l.units}` : l.minutes > 0 ? formatHours(l.minutes) : ''}
                    </td>
                    <td className="num">{formatMoney(l.billRate)}</td>
                    <td className="num">{formatMoney(l.amount)}</td>
                    <td>
                      <Button
                        size="sm"
                        variant="quiet"
                        aria-label={`Where did "${l.description}" come from?`}
                        onClick={() => setSourceLine(l.invoiceLineId)}
                      >
                        Where from?
                      </Button>
                    </td>
                  </tr>
                ))}
              </tbody>
              <tfoot>
                <tr>
                  <td colSpan={4}>Total</td>
                  <td className="num">{formatMoney(invoice.total)}</td>
                  <td />
                </tr>
              </tfoot>
            </table>
          </div>
        )}
      </Card>

      {sourceLine && (
        <LineSourceDialog invoiceId={id} lineId={sourceLine} onClose={() => setSourceLine(null)} />
      )}
      {can('AuditView') && invoice.status !== 'Draft' && <AuditPanel kind="Invoice" id={id} />}

      {pending === 'issue' && (
        <IssueInvoiceDialog
          invoice={{ invoiceId: id, facilityName: invoice.facilityName }}
          onClose={() => setPending(null)}
        />
      )}
      {pending === 'payment' && (
        <RecordPaymentDialog
          invoice={{
            invoiceId: id,
            invoiceNumber: invoice.invoiceNumber,
            amountDue: invoice.amountDue,
          }}
          onClose={() => setPending(null)}
        />
      )}
      <ConfirmDialog
        open={typeof pending === 'object' && pending !== null}
        title="Delete this payment?"
        consequence={
          <p>
            The payment is removed and the amount due goes back up. A paid invoice becomes issued
            again.
          </p>
        }
        confirmLabel="Delete payment"
        danger
        busy={unpay.isPending}
        onCancel={() => setPending(null)}
        onConfirm={() =>
          typeof pending === 'object' &&
          pending !== null &&
          unpay.mutate({ id, paymentId: pending.unpay }, close)
        }
      />
      <ConfirmDialog
        open={pending === 'delete'}
        title="Delete this draft?"
        consequence={
          <p>The draft is removed. The timesheets stay approved and can go on another invoice.</p>
        }
        confirmLabel="Delete draft"
        danger
        busy={remove.isPending}
        onCancel={() => setPending(null)}
        onConfirm={() =>
          remove.mutate(id, {
            onSuccess: () => navigate('/invoices'),
            onSettled: () => setPending(null),
          })
        }
      />
      <ConfirmDialog
        open={pending === 'void'}
        title="Void this invoice?"
        consequence={
          <>
            <p>
              The invoice number stays on record as void and its timesheets become available for a
              new invoice.
            </p>
            <Field label="Reason (at least 5 characters)">
              {(fid) => (
                <textarea id={fid} value={reason} onChange={(e) => setReason(e.target.value)} />
              )}
            </Field>
          </>
        }
        confirmLabel="Void invoice"
        danger
        busy={voidInvoice.isPending}
        onCancel={() => setPending(null)}
        onConfirm={() =>
          reason.trim().length >= 5 && voidInvoice.mutate({ id, reason: reason.trim() }, close)
        }
      />
    </div>
  )
}
