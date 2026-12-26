import { useState } from 'react'
import type { FormEvent } from 'react'
import { ApiError } from '../lib/api'
import { formatDate } from '../lib/format'
import {
  useCreateDelegation,
  useDelegateCandidates,
  useDelegations,
  useDeleteDelegation,
  useFacilities,
} from '../lib/queries'
import { useToast } from './toastContext'
import { Button, Card, EmptyState, ErrorState, Field } from './ui'

const today = () => new Date().toISOString().slice(0, 10)

/**
 * An approver's out-of-office hand-over: pick a colleague and the dates, and they are asked about your timesheets too
 * and can decide them. You can still decide as well. Shown on the profile page to approvers.
 */
export function OutOfOffice() {
  const toast = useToast()
  const delegations = useDelegations()
  const candidates = useDelegateCandidates()
  const facilities = useFacilities()
  const create = useCreateDelegation()
  const remove = useDeleteDelegation()
  const [to, setTo] = useState('')
  const [facilityId, setFacilityId] = useState('')
  const [start, setStart] = useState(today())
  const [end, setEnd] = useState(today())

  const submit = (e: FormEvent) => {
    e.preventDefault()
    create.mutate(
      { toUserId: to, facilityId: facilityId || null, startDate: start, endDate: end },
      { onSuccess: () => toast.show('Your out of office is set.') },
    )
  }

  return (
    <Card title="Out of office">
      <div className="stack">
        <p>
          While you are away, a colleague is asked about your timesheets as well and can approve
          them. You can still approve too.
        </p>
        {delegations.isError && (
          <ErrorState error={delegations.error} retry={() => void delegations.refetch()} />
        )}
        {delegations.data &&
          (delegations.data.length === 0 ? (
            <EmptyState>No hand-overs set.</EmptyState>
          ) : (
            <ul>
              {delegations.data.map((d) => (
                <li key={d.delegationId}>
                  {d.isMine
                    ? `${d.toName} covers ${d.facilityName ?? 'all your facilities'}`
                    : `You cover ${d.fromName} at ${d.facilityName ?? 'all their facilities'}`}
                  {`, ${formatDate(d.startDate)} to ${formatDate(d.endDate)}`}
                  {d.isInEffect ? ' (now)' : ''}{' '}
                  {d.isMine && (
                    <Button
                      variant="quiet"
                      busy={remove.isPending}
                      onClick={() => remove.mutate(d.delegationId)}
                    >
                      {`End hand-over to ${d.toName}`}
                    </Button>
                  )}
                </li>
              ))}
            </ul>
          ))}
        <form className="stack" onSubmit={submit} aria-label="Set out of office">
          <Field label="Covered by">
            {(id) => (
              <select id={id} required value={to} onChange={(e) => setTo(e.target.value)}>
                <option value="">Choose an approver</option>
                {candidates.data?.map((c) => (
                  <option key={c.appUserId} value={c.appUserId}>
                    {c.displayName}
                  </option>
                ))}
              </select>
            )}
          </Field>
          <Field label="Where">
            {(id) => (
              <select id={id} value={facilityId} onChange={(e) => setFacilityId(e.target.value)}>
                <option value="">All my facilities</option>
                {facilities.data?.map((f) => (
                  <option key={f.facilityId} value={f.facilityId}>
                    {f.name}
                  </option>
                ))}
              </select>
            )}
          </Field>
          <Field label="First day">
            {(id) => (
              <input
                id={id}
                type="date"
                required
                value={start}
                onChange={(e) => setStart(e.target.value)}
              />
            )}
          </Field>
          <Field label="Last day">
            {(id) => (
              <input
                id={id}
                type="date"
                required
                value={end}
                onChange={(e) => setEnd(e.target.value)}
              />
            )}
          </Field>
          {create.isError && (
            <p role="alert" className="state state-error">
              {create.error instanceof ApiError ? create.error.message : 'Could not save.'}
            </p>
          )}
          <div>
            <Button type="submit" variant="primary" busy={create.isPending}>
              Set out of office
            </Button>
          </div>
        </form>
      </div>
    </Card>
  )
}
