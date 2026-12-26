import { useState } from 'react'
import type { FormEvent } from 'react'
import type { Assignment, OvertimeRuleName } from '../lib/api'
import { useAuth } from '../auth/auth'
import { assignmentBody } from '../lib/assignments'
import { formatDate, formatUtcDate } from '../lib/format'
import {
  useFacilities,
  useOvertimeDefault,
  useOvertimeHistory,
  useOvertimeRules,
  useUpdateAssignment,
} from '../lib/queries'
import { SkeletonRows } from './Skeletons'
import { Button, Card, ErrorState, Field } from './ui'

/** The assignment's overtime rule: what it means, the facility state's default, the change history and (for staff) a form to change it. */
export function OvertimePanel({ assignment }: { assignment: Assignment }) {
  const { can } = useAuth()
  const rules = useOvertimeRules()
  const facilities = useFacilities()
  const state = facilities.data?.find((f) => f.facilityId === assignment.facilityId)?.state
  const stateDefault = useOvertimeDefault(state, can('AssignmentManage'))
  const history = useOvertimeHistory(assignment.assignmentId)
  const update = useUpdateAssignment()
  const [editing, setEditing] = useState(false)
  const [rule, setRule] = useState<OvertimeRuleName>(assignment.overtimeRule)
  const [reason, setReason] = useState('')
  const [anchor, setAnchor] = useState(assignment.periodAnchorDate ?? '')

  const current = rules.data?.find((r) => r.rule === assignment.overtimeRule)
  const chosen = rules.data?.find((r) => r.rule === rule)
  const changing = rule !== assignment.overtimeRule

  function submit(event: FormEvent) {
    event.preventDefault()
    update.mutate(
      {
        id: assignment.assignmentId,
        body: assignmentBody(assignment, {
          overtimeRule: rule,
          overtimeRuleReason: reason.trim() || null,
          periodAnchorDate: chosen?.needsPeriodAnchor ? anchor || null : null,
        }),
      },
      {
        onSuccess: () => {
          setEditing(false)
          setReason('')
        },
      },
    )
  }

  return (
    <Card
      title="Overtime rule"
      actions={
        can('AssignmentManage') && !editing ? (
          <Button onClick={() => setEditing(true)}>Change rule</Button>
        ) : undefined
      }
    >
      {rules.isPending && <SkeletonRows rows={2} label="Loading the overtime rule..." />}
      {rules.isError && <ErrorState error={rules.error} retry={() => void rules.refetch()} />}
      {current && (
        <div className="stack">
          <p>
            <strong>{current.name}.</strong> {current.summary}
          </p>
          <ul>
            {current.thresholds.map((t) => (
              <li key={t}>{t}</li>
            ))}
          </ul>
          {assignment.periodAnchorDate && (
            <p>The 14-day period starts on {formatDate(assignment.periodAnchorDate)}.</p>
          )}
        </div>
      )}
      {stateDefault.data && (
        <p className="muted">
          Default for {state ?? 'a facility with no state'}:{' '}
          {rules.data?.find((r) => r.rule === stateDefault.data.rule)?.name}.{' '}
          {stateDefault.data.reason}
        </p>
      )}
      {editing && (
        <form className="stack" onSubmit={submit}>
          <div className="form-grid">
            <Field label="Overtime rule">
              {(id) => (
                <select
                  id={id}
                  value={rule}
                  onChange={(e) => setRule(e.target.value as OvertimeRuleName)}
                >
                  {rules.data?.map((r) => (
                    <option key={r.rule} value={r.rule}>
                      {r.name}
                    </option>
                  ))}
                </select>
              )}
            </Field>
            {chosen?.needsPeriodAnchor && (
              <Field
                label="First day of the 14-day period"
                hint="The first day of a facility week. Fixed once timesheets exist."
              >
                {(id) => (
                  <input
                    id={id}
                    type="date"
                    required
                    value={anchor}
                    onChange={(e) => setAnchor(e.target.value)}
                  />
                )}
              </Field>
            )}
          </div>
          <Field
            label={changing ? 'Why is the rule changing?' : 'Note (optional)'}
            hint="Kept in the history below."
          >
            {(id) => (
              <textarea
                id={id}
                required={changing}
                maxLength={500}
                value={reason}
                onChange={(e) => setReason(e.target.value)}
              />
            )}
          </Field>
          {chosen && <p className="muted">{chosen.summary}</p>}
          {update.isError && <ErrorState error={update.error} />}
          <div className="row row-end">
            <Button onClick={() => setEditing(false)}>Cancel</Button>
            <Button type="submit" variant="primary" busy={update.isPending}>
              Save rule
            </Button>
          </div>
        </form>
      )}
      <h3>History</h3>
      {history.isPending && <SkeletonRows rows={2} label="Loading the history..." />}
      {history.isError && <ErrorState error={history.error} retry={() => void history.refetch()} />}
      {history.data && (
        <ul>
          {history.data.map((h) => (
            <li key={h.changedUtc + h.toRule}>
              {formatUtcDate(h.changedUtc)}:{' '}
              {rules.data?.find((r) => r.rule === h.toRule)?.name ?? h.toRule}
              {h.changedByName ? ` by ${h.changedByName}` : ''}. {h.reason}
            </li>
          ))}
        </ul>
      )}
    </Card>
  )
}
