import { useState } from 'react'
import type { FormEvent } from 'react'
import { useAuth } from '../auth/auth'
import type { User, UserRole, UserStatus } from '../lib/api'
import {
  useCreateUser,
  useFacilities,
  useResendInvite,
  useRevokeInvite,
  useSendUserPasswordReset,
  useSetApproverFacilities,
  useUnlockUser,
  useUpdateUser,
  useUsers,
} from '../lib/queries'
import { formatUtc } from '../lib/format'
import { usePaging } from '../lib/paging'
import { Pager } from '../components/Pager'
import { SearchBox } from '../components/SearchBox'
import { SortHeader } from '../components/SortHeader'
import { PASSWORD_RULE } from '../components/PasswordForm'
import { StatusBadge } from '../components/StatusBadge'
import { useToast } from '../components/toastContext'
import {
  Button,
  ConfirmDialog,
  EmptyState,
  ErrorState,
  Field,
  FormDialog,
  PageHeader,
  Spinner,
  Toggle,
} from '../components/ui'

const ROLES: UserRole[] = [
  'Admin',
  'Billing',
  'Payroll',
  'AccountManager',
  'Viewer',
  'Clinician',
  'Approver',
]
const STATUSES: UserStatus[] = ['Invited', 'Active', 'Locked', 'Deactivated']

type Pending = { kind: 'revoke' | 'deactivate'; user: User } | { kind: 'reset'; user: User } | null

/** Everyone who can sign in: invite people, see who has not accepted yet, unlock, reset and deactivate. */
export default function Users() {
  const { can, user: me } = useAuth()
  const paging = usePaging()
  const [status, setStatus] = useState<'' | UserStatus>('')
  const users = useUsers({ Status: status || undefined, ...paging.query })
  const canManage = can('UserManage')
  const [inviting, setInviting] = useState(false)
  const [editing, setEditing] = useState<User | null>(null)

  const shown = users.data?.items ?? []
  const head = (field: string, label: string) => (
    <SortHeader
      field={field}
      order={paging.order ?? users.data?.order}
      sortable={users.data?.sortableFields}
      onSort={paging.toggleSort}
    >
      {label}
    </SortHeader>
  )

  return (
    <div className="stack">
      <PageHeader
        title="Users"
        subtitle="Who can sign in, what they can do, and whether they have accepted their invitation."
        actions={
          canManage && (
            <Button variant="primary" onClick={() => setInviting(true)}>
              Invite user
            </Button>
          )
        }
      />
      {inviting && <InviteForm onDone={() => setInviting(false)} />}
      {editing && (
        <EditForm
          key={editing.userId}
          user={editing}
          isSelf={editing.userId === me?.userId}
          onDone={() => setEditing(null)}
        />
      )}
      <div className="row" role="search">
        <SearchBox value={paging.search} onChange={paging.setSearch} placeholder="Name or email" />
        <Field label="Status">
          {(id) => (
            <select
              id={id}
              value={status}
              onChange={(e) => {
                setStatus(e.target.value as '' | UserStatus)
                paging.firstPage()
              }}
            >
              <option value="">All</option>
              {STATUSES.map((s) => (
                <option key={s} value={s}>
                  {s}
                </option>
              ))}
            </select>
          )}
        </Field>
      </div>
      {users.isPending && <Spinner label="Loading users" />}
      {users.isError && <ErrorState error={users.error} retry={() => void users.refetch()} />}
      {users.data && shown.length === 0 && <EmptyState>No users match.</EmptyState>}
      {shown.length > 0 && (
        <div className="table-wrap">
          <table>
            <caption className="sr-only">Users</caption>
            <thead>
              <tr>
                {head('displayName', 'Name')}
                {head('role', 'Role')}
                <th scope="col">Status</th>
                {head('lastLoginUtc', 'Last sign-in')}
                {canManage && <th scope="col">Actions</th>}
              </tr>
            </thead>
            <tbody>
              {shown.map((u) => (
                <UserRow
                  key={u.userId}
                  user={u}
                  canManage={canManage}
                  isSelf={u.userId === me?.userId}
                  onEdit={() => setEditing(u)}
                />
              ))}
            </tbody>
          </table>
        </div>
      )}
      {users.data && <Pager page={users.data} onPage={paging.setPage} onSize={paging.setSize} />}
    </div>
  )
}

function UserRow({
  user,
  canManage,
  isSelf,
  onEdit,
}: {
  user: User
  canManage: boolean
  isSelf: boolean
  onEdit: () => void
}) {
  const toast = useToast()
  const resend = useResendInvite()
  const revoke = useRevokeInvite()
  const reset = useSendUserPasswordReset()
  const unlock = useUnlockUser()
  const update = useUpdateUser()
  const [pending, setPending] = useState<Pending>(null)
  const failed = (e: unknown) => toast.show(e instanceof Error ? e.message : 'That did not work.')

  const toggleActive = () =>
    update.mutate(
      {
        id: user.userId,
        body: {
          displayName: user.displayName,
          role: user.role,
          isActive: user.status === 'Deactivated',
        },
      },
      {
        onSuccess: () =>
          toast.show(
            user.status === 'Deactivated'
              ? `${user.displayName} is active again.`
              : `${user.displayName} is deactivated.`,
          ),
        onError: failed,
      },
    )

  return (
    <tr>
      <th scope="row">
        {user.displayName}
        <small className="block muted">{user.email}</small>
      </th>
      <td>{user.role}</td>
      <td>
        <StatusBadge status={user.status} />
        {user.status === 'Locked' && user.lockedUntilUtc && (
          <small className="block muted">until {formatUtc(user.lockedUntilUtc)}</small>
        )}
      </td>
      <td>{user.lastLoginUtc ? formatUtc(user.lastLoginUtc) : 'Never'}</td>
      {canManage && (
        <td>
          <div className="row">
            <Button size="sm" onClick={onEdit}>
              Edit
            </Button>
            {user.status === 'Invited' && (
              <>
                <Button
                  size="sm"
                  busy={resend.isPending}
                  onClick={() =>
                    resend.mutate(user.userId, {
                      onSuccess: () =>
                        toast.show(`A new invitation is on its way to ${user.email}.`),
                      onError: failed,
                    })
                  }
                >
                  Resend invite
                </Button>
                <Button
                  size="sm"
                  variant="danger"
                  onClick={() => setPending({ kind: 'revoke', user })}
                >
                  Revoke invite
                </Button>
              </>
            )}
            {user.status === 'Locked' && (
              <Button
                size="sm"
                busy={unlock.isPending}
                onClick={() =>
                  unlock.mutate(user.userId, {
                    onSuccess: () => toast.show(`${user.displayName} can sign in again.`),
                    onError: failed,
                  })
                }
              >
                Unlock
              </Button>
            )}
            {(user.status === 'Active' || user.status === 'Locked') && (
              <Button size="sm" onClick={() => setPending({ kind: 'reset', user })}>
                Send password reset
              </Button>
            )}
            {user.status === 'Deactivated' && (
              <Button size="sm" busy={update.isPending} onClick={toggleActive}>
                Reactivate
              </Button>
            )}
            {(user.status === 'Active' || user.status === 'Locked') && !isSelf && (
              <Button
                size="sm"
                variant="danger"
                onClick={() => setPending({ kind: 'deactivate', user })}
              >
                Deactivate
              </Button>
            )}
          </div>
          <ConfirmDialog
            open={pending?.kind === 'revoke'}
            title="Revoke this invitation?"
            consequence={
              <p>
                {user.email} will no longer be able to use the link they were sent, and the account
                is deactivated. You can reactivate it later and send a new invitation.
              </p>
            }
            confirmLabel="Revoke invitation"
            danger
            busy={revoke.isPending}
            onCancel={() => setPending(null)}
            onConfirm={() =>
              revoke.mutate(user.userId, {
                onSuccess: () => {
                  setPending(null)
                  toast.show('The invitation is revoked.')
                },
                onError: failed,
              })
            }
          />
          <ConfirmDialog
            open={pending?.kind === 'reset'}
            title="Send a password reset?"
            consequence={
              <p>
                {user.email} will get a link to choose a new password. Their current password keeps
                working until they use it.
              </p>
            }
            confirmLabel="Send the link"
            busy={reset.isPending}
            onCancel={() => setPending(null)}
            onConfirm={() =>
              reset.mutate(user.userId, {
                onSuccess: () => {
                  setPending(null)
                  toast.show(`A reset link is on its way to ${user.email}.`)
                },
                onError: failed,
              })
            }
          />
          <ConfirmDialog
            open={pending?.kind === 'deactivate'}
            title={`Deactivate ${user.displayName}?`}
            consequence={
              <p>
                They are signed out everywhere straight away and cannot sign in until someone
                reactivates them. Their timesheets and history stay.
              </p>
            }
            confirmLabel="Deactivate"
            danger
            busy={update.isPending}
            onCancel={() => setPending(null)}
            onConfirm={() => {
              toggleActive()
              setPending(null)
            }}
          />
        </td>
      )}
    </tr>
  )
}

function InviteForm({ onDone }: { onDone: () => void }) {
  const create = useCreateUser()
  const toast = useToast()
  const [email, setEmail] = useState('')
  const [displayName, setDisplayName] = useState('')
  const [role, setRole] = useState<UserRole>('Billing')
  const [byInvite, setByInvite] = useState(true)
  const [password, setPassword] = useState('')

  const submit = (e: FormEvent) => {
    e.preventDefault()
    create.mutate(
      {
        email: email.trim(),
        displayName: displayName.trim(),
        role,
        sendInvite: byInvite,
        password: byInvite ? null : password,
      },
      {
        onSuccess: () => {
          toast.show(
            byInvite
              ? `An invitation is on its way to ${email.trim()}.`
              : `${displayName.trim()} can sign in now.`,
          )
          onDone()
        },
      },
    )
  }

  return (
    <FormDialog title="Invite a user" onClose={onDone}>
      <form className="stack" onSubmit={submit} aria-label="Invite a user">
        <Field label="Email">
          {(id) => (
            <input
              id={id}
              type="email"
              required
              value={email}
              onChange={(e) => setEmail(e.target.value)}
            />
          )}
        </Field>
        <Field label="Name">
          {(id) => (
            <input
              id={id}
              required
              value={displayName}
              onChange={(e) => setDisplayName(e.target.value)}
            />
          )}
        </Field>
        <Field label="Role">
          {(id) => (
            <select id={id} value={role} onChange={(e) => setRole(e.target.value as UserRole)}>
              {ROLES.map((r) => (
                <option key={r}>{r}</option>
              ))}
            </select>
          )}
        </Field>
        <fieldset>
          <legend>How they get in</legend>
          <label>
            <input type="radio" name="how" checked={byInvite} onChange={() => setByInvite(true)} />{' '}
            Email them an invitation to choose their own password
          </label>
          <label>
            <input
              type="radio"
              name="how"
              checked={!byInvite}
              onChange={() => setByInvite(false)}
            />{' '}
            I will give them a password
          </label>
        </fieldset>
        {!byInvite && (
          <Field label="Password" hint={PASSWORD_RULE}>
            {(id) => (
              <input
                id={id}
                type="password"
                autoComplete="new-password"
                required
                minLength={10}
                value={password}
                onChange={(e) => setPassword(e.target.value)}
              />
            )}
          </Field>
        )}
        {create.isError && <ErrorState error={create.error} />}
        <div className="row row-end">
          <Button onClick={onDone}>Cancel</Button>
          <Button type="submit" variant="primary" busy={create.isPending}>
            {byInvite ? 'Send invitation' : 'Create user'}
          </Button>
        </div>
      </form>
    </FormDialog>
  )
}

function EditForm({ user, isSelf, onDone }: { user: User; isSelf: boolean; onDone: () => void }) {
  const update = useUpdateUser()
  const setFacilities = useSetApproverFacilities()
  const facilities = useFacilities()
  const toast = useToast()
  const [displayName, setDisplayName] = useState(user.displayName)
  const [role, setRole] = useState<UserRole>(user.role)
  const [picked, setPicked] = useState<string[]>(user.facilityIds)

  const toggle = (id: string) =>
    setPicked((all) => (all.includes(id) ? all.filter((x) => x !== id) : [...all, id]))

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    try {
      await update.mutateAsync({
        id: user.userId,
        body: { displayName: displayName.trim(), role, isActive: user.status !== 'Deactivated' },
      })
      if (role === 'Approver') {
        await setFacilities.mutateAsync({
          userId: user.userId,
          add: picked.filter((id) => !user.facilityIds.includes(id)),
          remove: user.facilityIds.filter((id) => !picked.includes(id)),
        })
      }
      toast.show(`${displayName.trim()} is saved.`)
      onDone()
    } catch {
      // The error is shown below from the mutation state.
    }
  }

  const error = update.error ?? setFacilities.error
  return (
    <FormDialog title={`Edit ${user.displayName}`} onClose={onDone}>
      <form className="stack" onSubmit={(e) => void submit(e)} aria-label="Edit user">
        <Field label="Name">
          {(id) => (
            <input
              id={id}
              required
              value={displayName}
              onChange={(e) => setDisplayName(e.target.value)}
            />
          )}
        </Field>
        <Field
          label="Role"
          hint={
            isSelf
              ? 'You cannot change your own role.'
              : 'Changing the role signs the person out so it takes effect.'
          }
        >
          {(id) => (
            <select
              id={id}
              value={role}
              disabled={isSelf}
              onChange={(e) => setRole(e.target.value as UserRole)}
            >
              {ROLES.map((r) => (
                <option key={r}>{r}</option>
              ))}
            </select>
          )}
        </Field>
        {role === 'Approver' && (
          <fieldset className="toggle-group">
            <legend>Facilities they approve for</legend>
            {facilities.data?.map((f) => (
              <Toggle
                key={f.facilityId}
                checked={picked.includes(f.facilityId)}
                onChange={() => toggle(f.facilityId)}
                label={f.name}
              />
            ))}
          </fieldset>
        )}
        {error && <ErrorState error={error} />}
        <div className="row row-end">
          <Button onClick={onDone}>Cancel</Button>
          <Button
            type="submit"
            variant="primary"
            busy={update.isPending || setFacilities.isPending}
          >
            Save
          </Button>
        </div>
      </form>
    </FormDialog>
  )
}
