import { useState } from 'react'
import { Link } from 'react-router-dom'
import type { AuditEntityKind, AuditEntry } from '../lib/api'
import { ENTITY_KIND_LABEL, SOURCE_LABEL, entityPath } from '../lib/audit'
import { formatUtc, humanize } from '../lib/format'
import { useAudit } from '../lib/queries'
import { Pager } from './Pager'
import { Button, Card, EmptyState, ErrorState, Spinner } from './ui'

/** What changed in an entry, as a small before and after table. Nothing is drawn for an entry that is not an edit. */
export function AuditChanges({ entry }: { entry: AuditEntry }) {
  if (entry.changes.length === 0) return null
  return (
    <table className="audit-changes" aria-label={`Changes: ${entry.action}`}>
      <thead>
        <tr>
          <th scope="col">Field</th>
          <th scope="col">Before</th>
          <th scope="col">After</th>
        </tr>
      </thead>
      <tbody>
        {entry.changes.map((c) => (
          <tr key={c.field}>
            <th scope="row">{c.field}</th>
            <td>{c.before ?? <span className="muted">(none)</span>}</td>
            <td>{c.after ?? <span className="muted">(none)</span>}</td>
          </tr>
        ))}
      </tbody>
    </table>
  )
}

/** One entry: what happened, who did it and from where, then the change table. */
export function AuditEntryItem({ entry, showRecord }: { entry: AuditEntry; showRecord?: boolean }) {
  const path = showRecord ? entityPath(entry.entityKind, entry.entityId) : null
  return (
    <li className="audit-entry">
      <div className="audit-head">
        <strong>{entry.action}</strong>
        <span className="muted small">{SOURCE_LABEL[entry.source]}</span>
        <span className="muted small">{formatUtc(entry.occurredUtc)}</span>
      </div>
      <p>{entry.summary}</p>
      <p className="muted small">
        {entry.actorName}
        {entry.actorRole ? ` (${humanize(entry.actorRole)})` : ''}
        {entry.ipAddress ? ` from ${entry.ipAddress}` : ''}
        {showRecord && (
          <>
            {' '}
            on {ENTITY_KIND_LABEL[entry.entityKind].toLowerCase()}
            {path && (
              <>
                {' '}
                <Link to={path}>open</Link>
              </>
            )}
          </>
        )}
      </p>
      <AuditChanges entry={entry} />
    </li>
  )
}

/**
 * The audit trail of one timesheet, invoice or assignment. Closed until asked for, so a page does not read the trail for everyone who
 * only wants the numbers. An assignment's trail also holds its rate cards' changes and its overtime rule history.
 */
export function AuditPanel({ kind, id }: { kind: AuditEntityKind; id: string }) {
  const [open, setOpen] = useState(false)
  const [page, setPage] = useState(1)
  const [size, setSize] = useState(25)
  const trail = useAudit({ EntityKind: kind, EntityId: id, PageNumber: page, PageSize: size }, open)

  return (
    <Card
      title="Audit trail"
      actions={
        <Button aria-expanded={open} onClick={() => setOpen(!open)}>
          {open ? 'Hide' : 'Show'}
        </Button>
      }
    >
      {!open && (
        <p className="muted">
          Who changed what on this {ENTITY_KIND_LABEL[kind].toLowerCase()}, and when.
        </p>
      )}
      {open && trail.isPending && <Spinner label="Loading the audit trail" />}
      {open && trail.isError && (
        <ErrorState error={trail.error} retry={() => void trail.refetch()} />
      )}
      {open &&
        trail.data &&
        (trail.data.items.length === 0 ? (
          <EmptyState>Nothing has been recorded yet.</EmptyState>
        ) : (
          <>
            <ul className="audit-list" aria-label="Audit trail">
              {trail.data.items.map((e) => (
                <AuditEntryItem key={e.entryId} entry={e} />
              ))}
            </ul>
            <Pager
              page={trail.data}
              onPage={setPage}
              onSize={(s) => {
                setSize(s)
                setPage(1)
              }}
            />
          </>
        ))}
    </Card>
  )
}
