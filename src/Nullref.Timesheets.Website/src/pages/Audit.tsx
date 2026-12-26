import { useState } from 'react'
import type { AuditEntityKind, AuditSource } from '../lib/api'
import { ENTITY_KIND_FILTERS, ENTITY_KIND_LABEL, SOURCE_FILTERS, SOURCE_LABEL } from '../lib/audit'
import { usePaging } from '../lib/paging'
import { useAudit, useDownloadAuditCsv } from '../lib/queries'
import { saveBlob } from '../lib/download'
import { AuditEntryItem } from '../components/AuditTrail'
import { Pager } from '../components/Pager'
import { SearchBox } from '../components/SearchBox'
import { Button, Card, EmptyState, ErrorState, Field, PageHeader, Spinner } from '../components/ui'

/** The most rows one export holds; the API cuts the file there. */
const EXPORT_LIMIT = 10000

/**
 * Everything that was changed, approved, signed, issued, voided, exported or paid, newest first. Filter by the kind of record, where the
 * entry came from, who or what it says, and the dates, then download the same rows as a CSV file.
 */
export default function Audit() {
  const paging = usePaging()
  const [kind, setKind] = useState<AuditEntityKind | ''>('')
  const [source, setSource] = useState<AuditSource | ''>('')
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')

  const filter = {
    EntityKind: kind || undefined,
    Source: source || undefined,
    From: from || undefined,
    To: to || undefined,
  }
  const trail = useAudit({ ...filter, ...paging.query })
  const csv = useDownloadAuditCsv()
  const badDates = from !== '' && to !== '' && to < from

  const reset = (change: () => void) => {
    change()
    paging.firstPage()
  }

  return (
    <div className="stack">
      <PageHeader
        title="Audit trail"
        subtitle="Who changed, approved, signed, issued, voided, exported or paid what, when and from where."
      />
      <form className="filters" role="search" onSubmit={(e) => e.preventDefault()}>
        <SearchBox
          value={paging.search}
          onChange={paging.setSearch}
          placeholder="Person or words in the entry"
        />
        <Field label="Record">
          {(id) => (
            <select
              id={id}
              value={kind}
              onChange={(e) => reset(() => setKind(e.target.value as AuditEntityKind | ''))}
            >
              <option value="">Everything</option>
              {ENTITY_KIND_FILTERS.map((k) => (
                <option key={k} value={k}>
                  {ENTITY_KIND_LABEL[k]}
                </option>
              ))}
            </select>
          )}
        </Field>
        <Field label="Kind of entry">
          {(id) => (
            <select
              id={id}
              value={source}
              onChange={(e) => reset(() => setSource(e.target.value as AuditSource | ''))}
            >
              <option value="">All kinds</option>
              {SOURCE_FILTERS.map((s) => (
                <option key={s} value={s}>
                  {SOURCE_LABEL[s]}
                </option>
              ))}
            </select>
          )}
        </Field>
        <Field label="From">
          {(id) => (
            <input
              id={id}
              type="date"
              value={from}
              onChange={(e) => reset(() => setFrom(e.target.value))}
            />
          )}
        </Field>
        <Field label="To">
          {(id) => (
            <input
              id={id}
              type="date"
              value={to}
              onChange={(e) => reset(() => setTo(e.target.value))}
            />
          )}
        </Field>
      </form>
      {badDates && <p className="state state-error">The end date is before the start date.</p>}

      <Card
        title="Entries"
        actions={
          <Button
            busy={csv.isPending}
            disabled={badDates}
            onClick={() =>
              csv.mutate(
                { ...filter, Search: paging.query.Search },
                { onSuccess: (blob) => saveBlob(blob, 'audit-trail.csv') },
              )
            }
          >
            Download CSV
          </Button>
        }
      >
        {csv.isError && <ErrorState error={csv.error} />}
        {trail.isPending && <Spinner label="Loading the audit trail" />}
        {trail.isError && <ErrorState error={trail.error} retry={() => void trail.refetch()} />}
        {trail.data &&
          (trail.data.items.length === 0 ? (
            <EmptyState>No entries match.</EmptyState>
          ) : (
            <>
              <ul className="audit-list" aria-label="Audit trail">
                {trail.data.items.map((e) => (
                  <AuditEntryItem key={e.entryId} entry={e} showRecord />
                ))}
              </ul>
              {trail.data.totalItems > EXPORT_LIMIT && (
                <p className="muted small">
                  The download holds the newest {EXPORT_LIMIT.toLocaleString('en-US')} of{' '}
                  {trail.data.totalItems.toLocaleString('en-US')} entries. Narrow the dates to get
                  the rest.
                </p>
              )}
              <Pager page={trail.data} onPage={paging.setPage} onSize={paging.setSize} />
            </>
          ))}
      </Card>
    </div>
  )
}
