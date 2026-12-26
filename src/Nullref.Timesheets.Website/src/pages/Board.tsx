import { useMemo, useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { useAuth } from '../auth/auth'
import {
  useBoardColumnPages,
  useFacilities,
  useTimesheetBoard,
  useTimesheets,
} from '../lib/queries'
import type { TimesheetBoardFilter, TimesheetListItem, TimesheetStatus } from '../lib/api'
import { useBoardActions } from '../lib/useBoardActions'
import type { BoardAction } from '../lib/boardActions'
import { formatHours, formatMoneyWhole, humanize, todayIso } from '../lib/format'
import { BOARD_STATUSES, buildColumns, totals } from '../lib/board'
import type { WorkerTypeFilter } from '../lib/board'
import { usePaging } from '../lib/paging'
import { readPreference, writePreference } from '../lib/storage'
import {
  Button,
  Card,
  ConfirmDialog,
  ErrorState,
  Field,
  PageHeader,
  Toggle,
} from '../components/ui'
import { TimesheetList } from '../components/TimesheetList'
import { TimesheetBoard } from '../components/TimesheetBoard'
import { BoardSkeleton } from '../components/BoardSkeleton'
import { SkeletonRows } from '../components/Skeletons'
import { Pager } from '../components/Pager'
import { SearchBox } from '../components/SearchBox'

type View = 'board' | 'table'
const VIEW_KEY = 'timesheets:timesheets-view'

function initialView(startsOnStatus: boolean): View {
  // A link that names one status (from the overview) is a list of that status, not the board of every status.
  return startsOnStatus || readPreference(VIEW_KEY) === 'table' ? 'table' : 'board'
}

function statusParam(value: string | null): TimesheetStatus | '' {
  return BOARD_STATUSES.find((s) => s === value) ?? ''
}

export default function Board() {
  // The overview links here with a facility, clinician, account manager, status or flags already chosen.
  const [params, setParams] = useSearchParams()
  const [view, setView] = useState<View>(() =>
    initialView(statusParam(params.get('status')) !== ''),
  )
  const [workerType, setWorkerType] = useState<WorkerTypeFilter>('')
  const [facilityId, setFacilityId] = useState(params.get('facilityId') ?? '')
  const [status, setStatus] = useState<TimesheetStatus | ''>(statusParam(params.get('status')))
  const [rejecting, setRejecting] = useState<TimesheetListItem | null>(null)
  const [reason, setReason] = useState('')
  const [flagged, setFlagged] = useState(params.get('flagged') === '1')
  const clinicianId = params.get('clinicianId') ?? undefined
  const accountManagerId = params.get('accountManagerId') ?? undefined
  const scope = clinicianId || accountManagerId ? (params.get('for') ?? 'one person') : null
  const { can } = useAuth()
  const caps = { canApprove: can('TimesheetApprove'), canRemind: can('TimesheetView') }
  const act = useBoardActions()
  const facilities = useFacilities()
  const paging = usePaging()
  const today = todayIso()

  // The server does the filtering, sorting and counting; the page only chooses what to ask for.
  const filter: TimesheetBoardFilter = {
    FacilityId: facilityId || undefined,
    ClinicianId: clinicianId,
    AccountManagerUserId: accountManagerId,
    WorkerType: workerType || undefined,
    Search: paging.query.Search,
    Flagged: flagged || undefined,
  }

  const onAction = (action: BoardAction, item: TimesheetListItem) => {
    if (action === 'reject') {
      setReason('')
      setRejecting(item)
    } else act.mutate({ item, action })
  }
  const closeReject = () => setRejecting(null)

  const choose = (v: View) => {
    setView(v)
    writePreference(VIEW_KEY, v)
  }

  return (
    <div className="stack">
      <PageHeader
        title="Timesheets"
        actions={
          <div className="seg" role="group" aria-label="View">
            {(['board', 'table'] as const).map((v) => (
              <button
                key={v}
                type="button"
                className="seg-btn"
                aria-pressed={view === v}
                onClick={() => choose(v)}
              >
                {v === 'board' ? 'Board' : 'Table'}
              </button>
            ))}
          </div>
        }
      />
      {scope && (
        <p className="scope-chip" role="status">
          Showing only {accountManagerId ? `assignments managed by ${scope}` : scope}.{' '}
          <Button variant="quiet" onClick={() => setParams({}, { replace: true })}>
            Show everyone
          </Button>
        </p>
      )}
      <Card>
        <div className="form-grid">
          <SearchBox
            value={paging.search}
            onChange={paging.setSearch}
            placeholder="Clinician, role or facility"
          />
          <Field label="Facility">
            {(id) => (
              <select
                id={id}
                value={facilityId}
                onChange={(e) => {
                  setFacilityId(e.target.value)
                  paging.firstPage()
                }}
              >
                <option value="">All</option>
                {facilities.data?.map((f) => (
                  <option key={f.facilityId} value={f.facilityId}>
                    {f.name}
                  </option>
                ))}
              </select>
            )}
          </Field>
          <Field label="Worker type">
            {(id) => (
              <select
                id={id}
                value={workerType}
                onChange={(e) => {
                  setWorkerType(e.target.value as WorkerTypeFilter)
                  paging.firstPage()
                }}
              >
                <option value="">All</option>
                <option value="W2">W-2</option>
                <option value="Contractor1099">1099</option>
              </select>
            )}
          </Field>
          {caps.canRemind && (
            <Field label="Flags">
              {(id) => (
                <Toggle
                  id={id}
                  checked={flagged}
                  onChange={(on) => {
                    setFlagged(on)
                    paging.firstPage()
                  }}
                  label="Only timesheets with open flags"
                />
              )}
            </Field>
          )}
          {view === 'table' && (
            <Field label="Status">
              {(id) => (
                <select
                  id={id}
                  value={status}
                  onChange={(e) => {
                    setStatus(e.target.value as TimesheetStatus | '')
                    paging.firstPage()
                  }}
                >
                  <option value="">All</option>
                  {BOARD_STATUSES.map((s) => (
                    <option key={s} value={s}>
                      {humanize(s)}
                    </option>
                  ))}
                </select>
              )}
            </Field>
          )}
        </div>
      </Card>
      {view === 'board' ? (
        // Keyed by the filter, so "Load more" starts over whenever the filter changes.
        <BoardView
          key={JSON.stringify(filter)}
          filter={filter}
          today={today}
          caps={caps}
          onAction={onAction}
        />
      ) : (
        <TableView filter={filter} status={status} paging={paging} />
      )}
      <ConfirmDialog
        open={rejecting !== null}
        title="Reject this timesheet?"
        consequence={
          <>
            <p>
              {rejecting?.clinicianName} sees your reason, and the week goes back to them for
              changes.
            </p>
            <Field label="Reason (at least 5 characters)">
              {(fid) => (
                <textarea id={fid} value={reason} onChange={(e) => setReason(e.target.value)} />
              )}
            </Field>
          </>
        }
        confirmLabel="Reject"
        danger
        onCancel={closeReject}
        onConfirm={() => {
          if (!rejecting || reason.trim().length < 5) return
          act.mutate({ item: rejecting, action: 'reject', reason: reason.trim() })
          closeReject()
        }}
      />
    </div>
  )
}

function BoardView({
  filter,
  today,
  caps,
  onAction,
}: {
  filter: TimesheetBoardFilter
  today: string
  caps: { canApprove: boolean; canRemind: boolean }
  onAction: (action: BoardAction, item: TimesheetListItem) => void
}) {
  const board = useTimesheetBoard(filter)
  const [pages, setPages] = useState<Partial<Record<TimesheetStatus, number>>>({})
  const more = useBoardColumnPages(filter, pages, board.data?.pageSize ?? 25)
  const columns = useMemo(
    () => (board.data ? buildColumns(board.data, more.items) : []),
    [board.data, more.items],
  )
  const sum = totals(columns)

  if (board.isPending) return <BoardSkeleton />
  if (board.isError) return <ErrorState error={board.error} retry={() => void board.refetch()} />
  return (
    <>
      <p className="muted board-totals" role="status">
        {sum.count} {sum.count === 1 ? 'timesheet' : 'timesheets'} ·{' '}
        {formatHours(sum.minutes).replace(/\.00$/, '')} hours
        {sum.amount > 0 ? ` · ${formatMoneyWhole(sum.amount)} billable` : ''}
      </p>
      {more.error != null && <ErrorState error={more.error} />}
      <TimesheetBoard
        columns={columns}
        todayIso={today}
        caps={caps}
        onAction={onAction}
        onLoadMore={(s) => setPages((p) => ({ ...p, [s]: (p[s] ?? 1) + 1 }))}
      />
    </>
  )
}

function TableView({
  filter,
  status,
  paging,
}: {
  filter: TimesheetBoardFilter
  status: TimesheetStatus | ''
  paging: ReturnType<typeof usePaging>
}) {
  const sheets = useTimesheets({ ...filter, Status: status || undefined, ...paging.query })
  return (
    <Card>
      {sheets.isPending && <SkeletonRows rows={6} label="Loading timesheets..." />}
      {sheets.isError && <ErrorState error={sheets.error} retry={() => void sheets.refetch()} />}
      {sheets.data && (
        <>
          <TimesheetList
            items={sheets.data.items}
            empty="No timesheets match."
            order={paging.order ?? sheets.data.order}
            sortable={sheets.data.sortableFields}
            onSort={paging.toggleSort}
          />
          <Pager page={sheets.data} onPage={paging.setPage} onSize={paging.setSize} />
        </>
      )}
    </Card>
  )
}
