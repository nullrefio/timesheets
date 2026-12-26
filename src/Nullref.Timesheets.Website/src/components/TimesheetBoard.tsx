import { useEffect, useId, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import {
  DndContext,
  DragOverlay,
  MouseSensor,
  TouchSensor,
  useDraggable,
  useDroppable,
  useSensor,
  useSensors,
} from '@dnd-kit/core'
import type { DragEndEvent, DragOverEvent, DragStartEvent } from '@dnd-kit/core'
import type { TimesheetListItem, TimesheetStatus } from '../lib/api'
import { actionsFor, legalDrops } from '../lib/boardActions'
import { useAuth } from '../auth/auth'
import type { BoardAction, BoardCaps } from '../lib/boardActions'
import { formatHours, formatMoney, formatMoneyWhole, formatWeek, humanize } from '../lib/format'
import { initials, waitingDays } from '../lib/board'
import type { Column } from '../lib/board'
import { EmptyState } from './ui'

const hoursText = (minutes: number) => `${formatHours(minutes).replace(/\.00$/, '')}h`

function HoursBar({ total, overtime }: { total: number; overtime: number }) {
  const ot = Math.min(overtime, total)
  const otPct = total > 0 ? (ot / total) * 100 : 0
  return (
    <span className="hbar" aria-hidden="true">
      <span style={{ width: `${100 - otPct}%` }} className="hbar-reg" />
      {otPct > 0 && <span style={{ width: `${otPct}%` }} className="hbar-ot" />}
    </span>
  )
}

const ACTION_LABEL: Record<BoardAction, string> = {
  approve: 'Approve',
  reject: 'Reject…',
  remind: 'Remind approver',
}

type OnAction = (action: BoardAction, item: TimesheetListItem) => void

/** The "…" menu on a card: the accessible way to do everything dragging can do (and the reminder). */
function CardMenu({
  item,
  actions,
  onAction,
}: {
  item: TimesheetListItem
  actions: BoardAction[]
  onAction: OnAction
}) {
  const [open, setOpen] = useState(false)
  const [pos, setPos] = useState({ top: 0, right: 0 })
  const button = useRef<HTMLButtonElement>(null)
  const menu = useRef<HTMLUListElement>(null)

  const place = () => {
    const rect = button.current?.getBoundingClientRect()
    if (rect) setPos({ top: rect.bottom + 4, right: window.innerWidth - rect.right })
  }

  useEffect(() => {
    if (!open) return
    menu.current?.querySelector<HTMLElement>('[role="menuitem"]')?.focus({ preventScroll: true })
    const outside = (e: PointerEvent) => {
      if (!menu.current?.contains(e.target as Node) && !button.current?.contains(e.target as Node))
        setOpen(false)
    }
    // The menu is fixed so a scrolling column cannot clip it; it follows its button when anything scrolls.
    document.addEventListener('pointerdown', outside)
    window.addEventListener('scroll', place, true)
    window.addEventListener('resize', place)
    return () => {
      document.removeEventListener('pointerdown', outside)
      window.removeEventListener('scroll', place, true)
      window.removeEventListener('resize', place)
    }
  }, [open])

  const toggle = () => {
    place()
    setOpen((o) => !o)
  }
  const onKeyDown = (e: React.KeyboardEvent) => {
    if (e.key === 'Escape') {
      e.stopPropagation()
      setOpen(false)
      button.current?.focus()
      return
    }
    if (e.key !== 'ArrowDown' && e.key !== 'ArrowUp') return
    e.preventDefault()
    const items = Array.from(menu.current?.querySelectorAll<HTMLElement>('[role="menuitem"]') ?? [])
    const at = items.indexOf(document.activeElement as HTMLElement)
    const step = e.key === 'ArrowDown' ? 1 : -1
    items[(at + step + items.length) % items.length]?.focus()
  }

  return (
    <div className="bcard-menu">
      <button
        ref={button}
        type="button"
        className="bcard-menu-btn"
        aria-label={`Actions for ${item.clinicianName}`}
        aria-haspopup="menu"
        aria-expanded={open}
        onClick={toggle}
      >
        <span aria-hidden="true">⋯</span>
      </button>
      {open && (
        <ul
          ref={menu}
          role="menu"
          onKeyDown={onKeyDown}
          className="menu list-plain"
          aria-label={`Actions for ${item.clinicianName}`}
          style={{ top: pos.top, right: pos.right }}
        >
          {actions.map((a) => (
            <li key={a} role="none">
              <button
                type="button"
                role="menuitem"
                className="menu-item"
                onClick={() => {
                  setOpen(false)
                  onAction(a, item)
                }}
              >
                {ACTION_LABEL[a]}
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}

function CardFace({
  item,
  todayIso,
  padEnd,
}: {
  item: TimesheetListItem
  todayIso: string
  padEnd?: boolean
}) {
  const { can } = useAuth()
  const waiting = waitingDays(item, todayIso)
  const tags: string[] = []
  if (item.overtimeMinutes > 0) tags.push(`OT ${hoursText(item.overtimeMinutes)}`)
  if (item.expenseTotal > 0) tags.push(`Expenses ${formatMoney(item.expenseTotal)}`)
  if (item.submissionCount > 1) tags.push('Resubmitted')
  if (waiting !== null) tags.push(`Waiting ${waiting} days`)
  if (item.pendingCorrectionCount > 0)
    tags.push(
      `${item.pendingCorrectionCount} ${item.pendingCorrectionCount === 1 ? 'correction' : 'corrections'} pending`,
    )
  if (item.openFlagCount > 0 && can('TimesheetView', 'TimesheetApprove'))
    tags.push(`${item.openFlagCount} ${item.openFlagCount === 1 ? 'flag' : 'flags'}`)
  const w2 = item.workerType === 'W2'

  return (
    <>
      <span className={`bcard-who${padEnd ? ' bcard-who-pad' : ''}`}>
        <span className={`avatar-sm ${w2 ? 'avatar-w2' : 'avatar-1099'}`} aria-hidden="true">
          {initials(item.clinicianName)}
        </span>
        <span className="bcard-name">
          <b>{item.clinicianName}</b>
          <span className="muted small">
            {item.assignmentTitle ?? 'Clinician'} · {w2 ? 'W-2' : '1099'}
          </span>
        </span>
      </span>
      <span className="muted small">{item.facilityName}</span>
      <span className="muted small">{formatWeek(item.weekStart, item.weekEnd)}</span>
      <span className="bcard-hours mono">
        <span>{hoursText(item.totalPaidMinutes)}</span>
        <HoursBar total={item.totalPaidMinutes} overtime={item.overtimeMinutes} />
        <span>
          {item.billAmount === null || item.billAmount === undefined
            ? ''
            : formatMoneyWhole(item.billAmount)}
        </span>
      </span>
      {tags.length > 0 && (
        <span className="tags">
          {tags.map((t) => (
            <span key={t} className="tag">
              {t}
            </span>
          ))}
        </span>
      )}
    </>
  )
}

/**
 * One timesheet as a card: who, where, which week, hours, amount and what is notable about it. A waiting card also
 * has an actions menu and, for someone who may decide it, can be dragged onto Approved or Rejected.
 */
export function BoardCard({
  item,
  todayIso,
  caps,
  onAction,
}: {
  item: TimesheetListItem
  todayIso: string
  caps: BoardCaps
  onAction: OnAction
}) {
  const actions = actionsFor(item, caps)
  const draggable = legalDrops(item, caps).length > 0
  const { setNodeRef, listeners, isDragging } = useDraggable({
    id: item.timesheetId,
    disabled: !draggable,
  })

  return (
    <div
      ref={setNodeRef}
      className={`bcard${isDragging ? ' bcard-ghost' : ''}${draggable ? ' bcard-draggable' : ''}`}
      {...listeners}
    >
      <Link to={`/timesheets/${item.timesheetId}`} className="bcard-link">
        <CardFace item={item} todayIso={todayIso} padEnd={actions.length > 0} />
      </Link>
      {actions.length > 0 && <CardMenu item={item} actions={actions} onAction={onAction} />}
    </div>
  )
}

type DropState = 'idle' | 'legal' | 'illegal'

function BoardColumn({
  column,
  todayIso,
  caps,
  dropState,
  onAction,
  onLoadMore,
}: {
  column: Column
  todayIso: string
  caps: BoardCaps
  dropState: DropState
  onAction: OnAction
  onLoadMore: (status: TimesheetStatus) => void
}) {
  const id = useId()
  const token = column.status.toLowerCase()
  const { setNodeRef, isOver } = useDroppable({
    id: column.status,
    disabled: dropState !== 'legal',
  })
  return (
    <section
      ref={setNodeRef}
      className={`bcol${dropState === 'legal' ? ' bcol-legal' : ''}${dropState === 'illegal' ? ' bcol-dim' : ''}${isOver ? ' bcol-over' : ''}`}
      aria-labelledby={id}
    >
      <header className="bcol-head" style={{ ['--col' as string]: `var(--color-status-${token})` }}>
        <div className="bcol-title">
          <h2 id={id}>{humanize(column.status)}</h2>
          <span className="bcol-count mono">{column.count}</span>
        </div>
        <div className="bcol-sums muted small mono">
          <span>{hoursText(column.minutes)}</span>
          {column.hasAmount && <span>{formatMoneyWhole(column.amount)}</span>}
        </div>
        <span className="bcol-fill" aria-hidden="true">
          <span style={{ width: `${column.fill * 100}%` }} />
        </span>
      </header>
      <div className="bcol-body">
        {column.items.length === 0 ? (
          <p className="muted small bcol-empty">Nothing here.</p>
        ) : (
          <ul className="list-plain bcol-list">
            {column.items.map((t) => (
              <li key={t.timesheetId}>
                <BoardCard item={t} todayIso={todayIso} caps={caps} onAction={onAction} />
              </li>
            ))}
          </ul>
        )}
        {column.hidden > 0 && (
          <button
            type="button"
            className="btn btn-sm btn-quiet bcol-more"
            onClick={() => onLoadMore(column.status)}
          >
            Load more ({column.hidden} left)
          </button>
        )}
      </div>
    </section>
  )
}

/**
 * Five status columns side by side; each body scrolls on its own and the row scrolls sideways on a narrow screen.
 * Dragging a waiting card onto Approved or Rejected asks for that decision; the other columns dim while it is held.
 */
export function TimesheetBoard({
  columns,
  todayIso,
  caps,
  onAction,
  onLoadMore,
}: {
  columns: Column[]
  todayIso: string
  caps: BoardCaps
  onAction: OnAction
  onLoadMore: (status: TimesheetStatus) => void
}) {
  const [active, setActive] = useState<TimesheetListItem | null>(null)
  // A mouse drags after a few pixels (so a click still opens the card); a finger after a short hold (so the board still scrolls).
  const sensors = useSensors(
    useSensor(MouseSensor, { activationConstraint: { distance: 6 } }),
    useSensor(TouchSensor, { activationConstraint: { delay: 250, tolerance: 6 } }),
  )
  const find = (id: string | number) =>
    columns.flatMap((c) => c.items).find((t) => t.timesheetId === String(id)) ?? null

  const name = (id: string | number) => find(id)?.clinicianName ?? 'timesheet'
  // The library announces ids by default; say who and where instead.
  const announcements = {
    onDragStart: ({ active }: DragStartEvent) => `Picked up ${name(active.id)}'s timesheet.`,
    onDragOver: ({ active, over }: DragOverEvent) =>
      over ? `${name(active.id)}'s timesheet is over ${String(over.id)}.` : undefined,
    onDragEnd: ({ active, over }: DragEndEvent) =>
      over
        ? `Dropped ${name(active.id)}'s timesheet on ${String(over.id)}.`
        : 'Dropped. Nothing changed.',
    onDragCancel: () => 'Move cancelled. Nothing changed.',
  }

  const onDragStart = (e: DragStartEvent) => setActive(find(e.active.id))
  const onDragEnd = (e: DragEndEvent) => {
    const item = find(e.active.id)
    setActive(null)
    if (!item || !e.over) return
    const target = String(e.over.id) as TimesheetStatus
    if (!legalDrops(item, caps).includes(target)) return
    onAction(target === 'Approved' ? 'approve' : 'reject', item)
  }

  if (columns.every((c) => c.count === 0)) return <EmptyState>No timesheets match.</EmptyState>
  const legal = active ? legalDrops(active, caps) : []
  return (
    <DndContext
      sensors={sensors}
      accessibility={{ announcements }}
      onDragStart={onDragStart}
      onDragEnd={onDragEnd}
      onDragCancel={() => setActive(null)}
    >
      <div className="board" role="group" aria-label="Timesheets by status">
        {columns.map((c) => (
          <BoardColumn
            key={c.status}
            column={c}
            todayIso={todayIso}
            caps={caps}
            dropState={!active ? 'idle' : legal.includes(c.status) ? 'legal' : 'illegal'}
            onAction={onAction}
            onLoadMore={onLoadMore}
          />
        ))}
      </div>
      <DragOverlay>
        {active ? (
          <div className="bcard bcard-overlay">
            <span className="bcard-link">
              <CardFace item={active} todayIso={todayIso} />
            </span>
          </div>
        ) : null}
      </DragOverlay>
    </DndContext>
  )
}
