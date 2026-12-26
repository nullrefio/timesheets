import { useState } from 'react'
import { Link, NavLink } from 'react-router-dom'
import { useAuth } from '../auth/auth'
import { useTimesheets, useUnreadCount } from '../lib/queries'
import { Button } from './ui'
import { Logo } from './Logo'
import { ThemeToggle } from './ThemeToggle'
import { NAV_GROUPS } from './navLinks'
import { MessageBell } from './MessageBell'

function initials(name: string): string {
  const parts = name.split(/\s+/).filter(Boolean)
  return ((parts[0]?.[0] ?? '') + (parts.length > 1 ? (parts[parts.length - 1]?.[0] ?? '') : ''))
    .toUpperCase()
    .slice(0, 2)
}

/**
 * The signed-in navigation: a left sidebar from 900px up, a top bar with a menu button below that.
 * Links are filtered by the role's permissions; the pill beside Approvals counts submitted timesheets.
 */
export function Sidebar() {
  const { user, can, signOut } = useAuth()
  const [open, setOpen] = useState(false)
  // One row is enough: the pill only needs the total the server counted.
  const submitted = useTimesheets({ Status: 'Submitted', PageSize: 1 }, can('TimesheetApprove'))
  const submittedCount = submitted.data?.totalItems
  const unreadCount = useUnreadCount().data?.count

  const groups = NAV_GROUPS.map((g) => ({
    ...g,
    links: g.links.filter(
      (l) =>
        (!l.any || can(...l.any)) &&
        (!l.roles || (user && l.roles.includes(user.role))) &&
        (!l.clinician || !!user?.clinicianId),
    ),
  })).filter((g) => g.links.length > 0)

  return (
    <aside className="sidebar" data-open={open || undefined}>
      <div className="sidebar-bar">
        <Link to="/" className="sidebar-brand" aria-label="Timesheets home">
          <Logo />
          <span>Timesheets</span>
        </Link>
        <MessageBell />
        <button
          type="button"
          className="sidebar-toggle"
          aria-expanded={open}
          aria-controls="sidebar-panel"
          onClick={() => setOpen((v) => !v)}
        >
          {open ? 'Close' : 'Menu'}
        </button>
      </div>
      <div className="sidebar-panel" id="sidebar-panel">
        <nav aria-label="Main" className="sidebar-nav">
          {groups.map((g) => (
            <div key={g.label ?? 'main'} className="sidebar-group">
              {g.label && <p className="sidebar-heading">{g.label}</p>}
              <ul>
                {g.links.map((l) => (
                  <li key={l.to}>
                    <NavLink to={l.to} end={l.end} onClick={() => setOpen(false)}>
                      <span>{l.label}</span>
                      {l.countSubmitted && submittedCount ? (
                        <span className="pill" aria-label={`${submittedCount} waiting`}>
                          {submittedCount}
                        </span>
                      ) : null}
                      {l.countUnread && unreadCount ? (
                        <span className="pill" aria-label={`${unreadCount} unread`}>
                          {unreadCount}
                        </span>
                      ) : null}
                    </NavLink>
                  </li>
                ))}
              </ul>
            </div>
          ))}
        </nav>
        {user && (
          <div className="sidebar-user">
            <span className="avatar" aria-hidden="true">
              {initials(user.displayName)}
            </span>
            <div className="sidebar-who">
              <b>{user.displayName}</b>
              <span>{user.role}</span>
            </div>
            <ThemeToggle className="sidebar-theme" />
          </div>
        )}
        <Button className="sidebar-signout" onClick={signOut}>
          Sign out
        </Button>
      </div>
    </aside>
  )
}
