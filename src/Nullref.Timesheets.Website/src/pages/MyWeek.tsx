import { Link } from 'react-router-dom'
import { usePaging } from '../lib/paging'
import { Pager } from '../components/Pager'
import { useAssignmentChoices, useOpenTimesheet, useTimesheets } from '../lib/queries'
import type { Assignment } from '../lib/api'
import { addDays, formatDate, formatWeek, isWithin, todayIso } from '../lib/format'
import { StatusBadge } from '../components/StatusBadge'
import { PageHeader, Button, Card, EmptyState, ErrorState } from '../components/ui'
import { SkeletonDetail, SkeletonRows } from '../components/Skeletons'
import { TimesheetList } from '../components/TimesheetList'
import { ClockCard } from '../components/ClockCard'

export default function MyWeek() {
  const today = todayIso()
  const assignments = useAssignmentChoices()
  const paging = usePaging()
  const history = useTimesheets({ To: today, ...paging.query })

  if (assignments.isPending) return <SkeletonDetail label="Loading your assignments..." />
  if (assignments.isError)
    return <ErrorState error={assignments.error} retry={() => void assignments.refetch()} />

  const current = assignments.data.filter(
    (a) => a.status === 'Active' && isWithin(today, a.startDate, a.endDate),
  )

  return (
    <div className="stack">
      <PageHeader title="My week" />
      <ClockCard />
      {current.length === 0 ? (
        <EmptyState>
          You have no active assignment today. Ask your coordinator if you expected one.
        </EmptyState>
      ) : (
        current.map((a) => <ThisWeek key={a.assignmentId} assignment={a} today={today} />)
      )}
      <Card title="Earlier weeks">
        {history.isPending && <SkeletonRows rows={4} label="Loading earlier weeks..." />}
        {history.isError && (
          <ErrorState error={history.error} retry={() => void history.refetch()} />
        )}
        {history.data && (
          <>
            <TimesheetList
              items={history.data.items}
              empty="No timesheets yet."
              order={paging.order ?? history.data.order}
              sortable={history.data.sortableFields}
              onSort={paging.toggleSort}
            />
            <Pager page={history.data} onPage={paging.setPage} onSize={paging.setSize} />
          </>
        )}
      </Card>
    </div>
  )
}

function ThisWeek({ assignment, today }: { assignment: Assignment; today: string }) {
  const sheets = useTimesheets({
    AssignmentId: assignment.assignmentId,
    From: addDays(today, -6),
    To: addDays(today, 6),
  })
  const open = useOpenTimesheet()
  const found = sheets.data?.items.find((t) => isWithin(today, t.weekStart, t.weekEnd))

  return (
    <Card title={`${assignment.facilityName}${assignment.title ? `: ${assignment.title}` : ''}`}>
      <p className="muted">
        {formatDate(assignment.startDate)} to {formatDate(assignment.endDate)}
      </p>
      {sheets.isPending && <SkeletonRows rows={2} label="Loading this week..." />}
      {sheets.isError && <ErrorState error={sheets.error} retry={() => void sheets.refetch()} />}
      {sheets.data && found && (
        <div className="row row-between">
          <span>
            Week of {formatWeek(found.weekStart, found.weekEnd)}{' '}
            <StatusBadge status={found.status} />
          </span>
          <Link className="btn btn-primary" to={`/timesheets/${found.timesheetId}`}>
            {found.status === 'Draft' || found.status === 'Rejected' ? 'Enter hours' : 'View week'}
          </Link>
        </div>
      )}
      {sheets.data && !found && (
        <div className="stack">
          <p>You have not started this week.</p>
          <Button
            variant="primary"
            busy={open.isPending}
            onClick={() => open.mutate({ assignmentId: assignment.assignmentId, date: today })}
          >
            Start this week
          </Button>
          {open.isError && <ErrorState error={open.error} />}
        </div>
      )}
      {open.data && <Link to={`/timesheets/${open.data.timesheetId}`}>Open the week</Link>}
    </Card>
  )
}
