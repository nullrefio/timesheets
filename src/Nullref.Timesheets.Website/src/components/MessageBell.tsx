import { Link } from 'react-router-dom'
import { useUnreadCount } from '../lib/queries'

/** The bell in the top bar: a link to the inbox with the number of unread messages. */
export function MessageBell() {
  const unread = useUnreadCount().data?.count ?? 0
  return (
    <Link
      to="/messages"
      className="bell"
      aria-label={unread > 0 ? `Messages, ${unread} unread` : 'Messages'}
    >
      <svg viewBox="0 0 24 24" width="20" height="20" aria-hidden="true" focusable="false">
        <path
          d="M12 3a6 6 0 0 0-6 6v3.5L4.5 16h15L18 12.5V9a6 6 0 0 0-6-6Zm-2 15a2 2 0 0 0 4 0"
          fill="none"
          stroke="currentColor"
          strokeWidth="1.6"
          strokeLinecap="round"
          strokeLinejoin="round"
        />
      </svg>
      {unread > 0 && (
        <span className="bell-count" aria-hidden="true">
          {unread > 99 ? '99+' : unread}
        </span>
      )}
    </Link>
  )
}
