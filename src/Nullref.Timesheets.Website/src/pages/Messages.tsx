import { useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { useAuth } from '../auth/auth'
import type { Message, MessageFilter, NotificationChannel } from '../lib/api'
import { formatUtc } from '../lib/format'
import { CHANNEL_LABEL, DELIVERY_LABEL, isUnread, kindLabel } from '../lib/messages'
import { useMarkMessageRead, useMessage, useMessages } from '../lib/queries'
import { usePaging } from '../lib/paging'
import { Pager } from '../components/Pager'
import { SearchBox } from '../components/SearchBox'
import { Card, EmptyState, ErrorState, Field, PageHeader, Spinner, Toggle } from '../components/ui'

type Scope = 'mine' | 'all'

/** The caller's inbox: every email and text the app sent, with the message itself. Admins can switch to everyone's. */
export default function Messages() {
  const { can } = useAuth()
  const [scope, setScope] = useState<Scope>('mine')
  const [channel, setChannel] = useState<NotificationChannel | ''>('')
  const [unreadOnly, setUnreadOnly] = useState(false)
  // `/messages?m=<id>` opens that message, which is how the timesheet history links to one.
  const [params] = useSearchParams()
  const paging = usePaging()
  const [picked, setSelected] = useState<string | null>(params.get('m'))

  const filter: MessageFilter = {
    Channel: channel || undefined,
    UnreadOnly: unreadOnly || undefined,
    AllRecipients: scope === 'all' || undefined,
    ...paging.query,
  }
  const list = useMessages(filter)
  // `/messages?open=approval` opens the newest approval email, which is where the public site's demo button lands.
  const newestApproval =
    params.get('open') === 'approval'
      ? list.data?.items.find((m) => m.kind === 'ApprovalRequested' && m.channel === 'Email')
      : undefined
  const selected = picked ?? newestApproval?.messageId ?? null
  const markRead = useMarkMessageRead()

  const open = (m: Message) => {
    setSelected(m.messageId)
    if (scope === 'mine' && isUnread(m)) markRead.mutate(m.messageId)
  }

  return (
    <div className="stack">
      <PageHeader
        title="Messages"
        subtitle="Every email and text sent to you, with what became of it."
      />
      {can('UserView') && (
        <div role="tablist" aria-label="Whose messages" className="tabs">
          <button
            role="tab"
            type="button"
            aria-selected={scope === 'mine'}
            onClick={() => {
              setScope('mine')
              setSelected(null)
              paging.firstPage()
            }}
          >
            My messages
          </button>
          <button
            role="tab"
            type="button"
            aria-selected={scope === 'all'}
            onClick={() => {
              setScope('all')
              setSelected(null)
              paging.firstPage()
            }}
          >
            All messages
          </button>
        </div>
      )}
      <form className="filters" role="search" onSubmit={(e) => e.preventDefault()}>
        <SearchBox
          value={paging.search}
          onChange={paging.setSearch}
          placeholder="Subject, person or text"
        />
        <Field label="Channel">
          {(id) => (
            <select
              id={id}
              value={channel}
              onChange={(e) => {
                setChannel(e.target.value as NotificationChannel | '')
                paging.firstPage()
              }}
            >
              <option value="">Email and text</option>
              <option value="Email">Email</option>
              <option value="Sms">Text</option>
            </select>
          )}
        </Field>
        <Toggle
          checked={unreadOnly}
          onChange={(on) => {
            setUnreadOnly(on)
            paging.firstPage()
          }}
          label="Unread only"
        />
      </form>

      <div className="split">
        <Card title={scope === 'all' ? 'Everyone' : 'Inbox'}>
          {list.isPending && <Spinner label="Loading messages" />}
          {list.isError && <ErrorState error={list.error} retry={() => void list.refetch()} />}
          {list.data &&
            (list.data.items.length === 0 ? (
              <EmptyState>No messages match.</EmptyState>
            ) : (
              <ul className="message-list" aria-label="Messages">
                {list.data.items.map((m) => (
                  <li key={m.messageId}>
                    <button
                      type="button"
                      className="message-row"
                      data-unread={isUnread(m) || undefined}
                      aria-current={selected === m.messageId || undefined}
                      onClick={() => open(m)}
                    >
                      <span className="message-top">
                        <b>{m.subject}</b>
                        {isUnread(m) && <span className="dot" aria-label="Unread" />}
                      </span>
                      <span className="message-meta muted">
                        {CHANNEL_LABEL[m.channel]} ·{' '}
                        {scope === 'all' ? `${m.recipientName} · ` : ''}
                        {kindLabel(m)} · {formatUtc(m.createdUtc)}
                      </span>
                      <span className="message-preview">{m.preview}</span>
                    </button>
                  </li>
                ))}
              </ul>
            ))}
          {list.data && <Pager page={list.data} onPage={paging.setPage} onSize={paging.setSize} />}
        </Card>
        <MessagePane id={selected} />
      </div>
    </div>
  )
}

function MessagePane({ id }: { id: string | null }) {
  const message = useMessage(id)
  if (id === null)
    return (
      <Card title="Message">
        <EmptyState>Choose a message to read it.</EmptyState>
      </Card>
    )
  return (
    <Card title="Message">
      {message.isPending && <Spinner label="Opening the message" />}
      {message.isError && <ErrorState error={message.error} retry={() => void message.refetch()} />}
      {message.data && (
        <article className="message-detail">
          <h3>{message.data.subject}</h3>
          <dl className="facts">
            <dt>To</dt>
            <dd>
              {message.data.recipientName} ({message.data.recipientAddress})
            </dd>
            <dt>Sent</dt>
            <dd>{formatUtc(message.data.createdUtc)}</dd>
            <dt>Delivery</dt>
            <dd>
              {CHANNEL_LABEL[message.data.channel]}: {DELIVERY_LABEL[message.data.deliveryStatus]}
              {message.data.providerStatus ? ` (${message.data.providerStatus})` : ''}
            </dd>
          </dl>
          {message.data.htmlBody ? (
            // The body is HTML we generated. Scripts, forms and top-level navigation stay off; a button or link in the
            // message opens its page in a new tab (that is what `<base target>` and the two popup permissions allow).
            <iframe
              title="Message body"
              className="message-frame"
              sandbox="allow-popups allow-popups-to-escape-sandbox"
              srcDoc={`<base target="_blank">${message.data.htmlBody}`}
            />
          ) : (
            <p className="bubble">{message.data.textBody}</p>
          )}
        </article>
      )}
    </Card>
  )
}
