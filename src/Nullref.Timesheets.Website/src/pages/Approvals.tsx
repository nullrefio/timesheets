import { useState } from 'react'
import { useAuth } from '../auth/auth'
import { ApiError } from '../lib/api'
import type { ApproveManyResult } from '../lib/api'
import { useApproveMany, useTimesheets } from '../lib/queries'
import { usePaging } from '../lib/paging'
import { PageHeader, Card, ErrorState, Button, Field, Toggle } from '../components/ui'
import { SkeletonRows } from '../components/Skeletons'
import { TimesheetList } from '../components/TimesheetList'
import { Pager } from '../components/Pager'
import { SearchBox } from '../components/SearchBox'

export default function Approvals() {
  const { can } = useAuth()
  const paging = usePaging()
  const [flagged, setFlagged] = useState(false)
  const submitted = useTimesheets({
    Status: 'Submitted',
    Flagged: flagged || undefined,
    ...paging.query,
  })
  const approveMany = useApproveMany()
  const [selected, setSelected] = useState<ReadonlySet<string>>(new Set())
  const [fullName, setFullName] = useState('')
  const [result, setResult] = useState<ApproveManyResult | null>(null)

  const toggle = (id: string) =>
    setSelected((s) => {
      const next = new Set(s)
      if (!next.delete(id)) next.add(id)
      return next
    })
  const toggleAll = (ids: string[]) =>
    setSelected((s) => {
      const next = new Set(s)
      if (ids.every((id) => next.has(id))) ids.forEach((id) => next.delete(id))
      else ids.forEach((id) => next.add(id))
      return next
    })

  const approveSelected = () =>
    approveMany.mutate(
      { ids: [...selected], fullName },
      {
        onSuccess: (r) => {
          setResult(r)
          setSelected(new Set(r.failed.map((f) => f.timesheetId)))
        },
      },
    )

  return (
    <div className="stack">
      <PageHeader title="Waiting for your approval" />
      <Card>
        <div className="stack">
          <SearchBox
            value={paging.search}
            onChange={paging.setSearch}
            placeholder="Clinician or facility"
          />
          <Toggle
            checked={flagged}
            onChange={(on) => {
              setFlagged(on)
              paging.firstPage()
            }}
            label="Only timesheets with open flags"
          />
          {can('TimesheetApprove') && (
            <div className="stack" role="group" aria-label="Approve several">
              <Field label="Your full name (only where a facility asks approvers to sign)">
                {(id) => (
                  <input id={id} value={fullName} onChange={(e) => setFullName(e.target.value)} />
                )}
              </Field>
              <div>
                <Button
                  variant="primary"
                  disabled={selected.size === 0}
                  busy={approveMany.isPending}
                  onClick={approveSelected}
                >
                  {`Approve selected (${selected.size})`}
                </Button>
              </div>
              {approveMany.isError && (
                <p role="alert" className="state state-error">
                  {approveMany.error instanceof ApiError
                    ? approveMany.error.message
                    : 'Could not approve.'}
                </p>
              )}
              {result && result.approved.length > 0 && (
                <p role="status">
                  {`${result.approved.length} timesheet${result.approved.length === 1 ? '' : 's'} approved.`}
                </p>
              )}
              {result && result.failed.length > 0 && (
                <div role="alert" className="state state-error">
                  <p>
                    {result.failed.length} could not be approved and{' '}
                    {result.failed.length === 1 ? 'is' : 'are'} still selected:
                  </p>
                  <ul>
                    {result.failed.map((f) => (
                      <li key={f.timesheetId}>{f.message}</li>
                    ))}
                  </ul>
                </div>
              )}
            </div>
          )}
          {submitted.isPending && <SkeletonRows label="Loading timesheets..." />}
          {submitted.isError && (
            <ErrorState error={submitted.error} retry={() => void submitted.refetch()} />
          )}
          {submitted.data && (
            <>
              <TimesheetList
                items={submitted.data.items}
                empty="Nothing is waiting for approval."
                order={paging.order ?? submitted.data.order}
                sortable={submitted.data.sortableFields}
                onSort={paging.toggleSort}
                selection={
                  can('TimesheetApprove')
                    ? { selected, onToggle: toggle, onToggleAll: toggleAll }
                    : undefined
                }
              />
              <Pager page={submitted.data} onPage={paging.setPage} onSize={paging.setSize} />
            </>
          )}
        </div>
      </Card>
    </div>
  )
}
