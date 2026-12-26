import { useState } from 'react'
import type { FormEvent } from 'react'
import { useAuth } from '../auth/auth'
import type { ExpenseRules as Rules, MileageRateScope } from '../lib/api'
import { formatDate, humanize } from '../lib/format'
import {
  useAssignmentChoices,
  useCreateMileageRate,
  useDeleteMileageRate,
  useExpenseRules,
  useFacilities,
  useMileageRates,
  useSaveExpenseRules,
} from '../lib/queries'
import { SkeletonRows } from '../components/Skeletons'
import { useToast } from '../components/toastContext'
import {
  Button,
  Card,
  EmptyState,
  ErrorState,
  Field,
  FormDialog,
  PageHeader,
} from '../components/ui'

const TYPES = ['Travel', 'Lodging', 'Meals', 'Other'] as const
const SCOPES: MileageRateScope[] = ['Default', 'Facility', 'Assignment']

/** Mileage rates by scope and date, and each facility's expense markup, caps and receipt threshold. */
export default function ExpenseRules() {
  const { can } = useAuth()
  return (
    <div className="stack">
      <PageHeader
        title="Expense rules"
        subtitle="Mileage rates, expense markup on invoices, spending caps and when a receipt is required."
      />
      {can('RateCardManage') && <MileageRates />}
      {can('FacilityManage') && <FacilityRules />}
    </div>
  )
}

function MileageRates() {
  const rates = useMileageRates()
  const facilities = useFacilities()
  const assignments = useAssignmentChoices()
  const create = useCreateMileageRate()
  const remove = useDeleteMileageRate()
  const toast = useToast()
  const [scope, setScope] = useState<MileageRateScope>('Default')
  const [facilityId, setFacilityId] = useState('')
  const [assignmentId, setAssignmentId] = useState('')
  const [from, setFrom] = useState('')
  const [cents, setCents] = useState('')
  const [adding, setAdding] = useState(false)

  const submit = (e: FormEvent) => {
    e.preventDefault()
    create.mutate(
      {
        scope,
        facilityId: scope === 'Facility' ? facilityId : null,
        assignmentId: scope === 'Assignment' ? assignmentId : null,
        effectiveFrom: from,
        centsPerMile: Number(cents),
      },
      {
        onSuccess: () => {
          toast.show('The mileage rate is saved.')
          setCents('')
          setFrom('')
          setAdding(false)
        },
      },
    )
  }

  return (
    <Card
      title="Mileage rates"
      actions={
        <Button variant="primary" onClick={() => setAdding(true)}>
          Add rate
        </Button>
      }
    >
      <p className="muted">
        Clinicians are paid the assignment rate, or the default when there is none. Facilities are
        billed the facility rate, or the default. A rate applies from its date until the next one.
      </p>
      {rates.isPending && <SkeletonRows rows={3} label="Loading mileage rates..." />}
      {rates.isError && <ErrorState error={rates.error} retry={() => void rates.refetch()} />}
      {rates.data &&
        (rates.data.length === 0 ? (
          <EmptyState>No mileage rates yet.</EmptyState>
        ) : (
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Applies to</th>
                  <th>From</th>
                  <th>Cents per mile</th>
                  <th className="num">
                    <span className="skip">Actions</span>
                  </th>
                </tr>
              </thead>
              <tbody>
                {rates.data.map((r) => (
                  <tr key={r.mileageRateId}>
                    <td>
                      {r.scope === 'Default'
                        ? 'Everyone (default)'
                        : r.scope === 'Facility'
                          ? `Facility: ${r.facilityName}`
                          : `Assignment: ${r.assignmentLabel}`}
                    </td>
                    <td>{formatDate(r.effectiveFrom)}</td>
                    <td>{r.centsPerMile}</td>
                    <td className="num">
                      <Button
                        variant="quiet"
                        aria-label={`Delete the ${r.effectiveFrom} rate`}
                        onClick={() => remove.mutate(r.mileageRateId)}
                      >
                        Delete
                      </Button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ))}
      {remove.error != null && <ErrorState error={remove.error} />}
      {adding && (
        <FormDialog title="Add a mileage rate" onClose={() => setAdding(false)}>
          <form className="stack" onSubmit={submit} aria-label="Add a mileage rate">
            <Field label="Applies to">
              {(id) => (
                <select
                  id={id}
                  value={scope}
                  onChange={(e) => setScope(e.target.value as MileageRateScope)}
                >
                  {SCOPES.map((s) => (
                    <option key={s} value={s}>
                      {s === 'Default' ? 'Everyone (default)' : humanize(s)}
                    </option>
                  ))}
                </select>
              )}
            </Field>
            {scope === 'Facility' && (
              <Field label="Facility">
                {(id) => (
                  <select
                    id={id}
                    value={facilityId}
                    onChange={(e) => setFacilityId(e.target.value)}
                  >
                    <option value="">Choose a facility</option>
                    {facilities.data?.map((f) => (
                      <option key={f.facilityId} value={f.facilityId}>
                        {f.name}
                      </option>
                    ))}
                  </select>
                )}
              </Field>
            )}
            {scope === 'Assignment' && (
              <Field label="Assignment">
                {(id) => (
                  <select
                    id={id}
                    value={assignmentId}
                    onChange={(e) => setAssignmentId(e.target.value)}
                  >
                    <option value="">Choose an assignment</option>
                    {assignments.data?.map((a) => (
                      <option key={a.assignmentId} value={a.assignmentId}>
                        {a.clinicianName} at {a.facilityName}
                      </option>
                    ))}
                  </select>
                )}
              </Field>
            )}
            <Field label="Effective from">
              {(id) => (
                <input
                  id={id}
                  type="date"
                  required
                  value={from}
                  onChange={(e) => setFrom(e.target.value)}
                />
              )}
            </Field>
            <Field label="Cents per mile" hint="For example 72.5 for $0.725 a mile.">
              {(id) => (
                <input
                  id={id}
                  type="number"
                  step="0.001"
                  min="0"
                  required
                  value={cents}
                  onChange={(e) => setCents(e.target.value)}
                />
              )}
            </Field>
            {create.error != null && <ErrorState error={create.error} />}
            <div className="row row-end">
              <Button onClick={() => setAdding(false)}>Cancel</Button>
              <Button type="submit" variant="primary" busy={create.isPending}>
                Save rate
              </Button>
            </div>
          </form>
        </FormDialog>
      )}
    </Card>
  )
}

function FacilityRules() {
  const facilities = useFacilities()
  const [facilityId, setFacilityId] = useState('')
  const rules = useExpenseRules(facilityId)
  return (
    <Card title="Facility expense rules">
      <Field label="Facility">
        {(id) => (
          <select id={id} value={facilityId} onChange={(e) => setFacilityId(e.target.value)}>
            <option value="">Choose a facility</option>
            {facilities.data?.map((f) => (
              <option key={f.facilityId} value={f.facilityId}>
                {f.name}
              </option>
            ))}
          </select>
        )}
      </Field>
      {rules.isError && <ErrorState error={rules.error} retry={() => void rules.refetch()} />}
      {rules.data && <RulesForm key={JSON.stringify(rules.data)} rules={rules.data} />}
    </Card>
  )
}

const text = (n: number | null | undefined) => (n == null ? '' : String(n))
const num = (s: string) => (s.trim() === '' ? null : Number(s))

function RulesForm({ rules }: { rules: Rules }) {
  const save = useSaveExpenseRules()
  const toast = useToast()
  const [markup, setMarkup] = useState(text(rules.expenseMarkupPercent))
  const [rows, setRows] = useState(
    TYPES.map((t) => {
      const p = rules.policies.find((x) => x.expenseType === t)
      return {
        expenseType: t,
        maxPerItem: text(p?.maxPerItem),
        maxPerDay: text(p?.maxPerDay),
        receiptRequiredOver: text(p?.receiptRequiredOver),
      }
    }),
  )
  const change = (t: string, patch: Partial<(typeof rows)[number]>) =>
    setRows((all) => all.map((r) => (r.expenseType === t ? { ...r, ...patch } : r)))

  const submit = (e: FormEvent) => {
    e.preventDefault()
    save.mutate(
      {
        facilityId: rules.facilityId,
        body: {
          expenseMarkupPercent: Number(markup || 0),
          policies: rows
            .map((r) => ({
              expenseType: r.expenseType,
              maxPerItem: num(r.maxPerItem),
              maxPerDay: num(r.maxPerDay),
              receiptRequiredOver: num(r.receiptRequiredOver),
            }))
            .filter(
              (p) => p.maxPerItem != null || p.maxPerDay != null || p.receiptRequiredOver != null,
            ),
        },
      },
      { onSuccess: () => toast.show('The expense rules are saved.') },
    )
  }

  return (
    <form className="stack" onSubmit={submit} aria-label="Expense rules">
      <Field
        label="Markup on billed expenses (%)"
        hint="Added to the clinician's amount on the invoice."
      >
        {(id) => (
          <input
            id={id}
            type="number"
            step="0.01"
            min="0"
            value={markup}
            onChange={(e) => setMarkup(e.target.value)}
          />
        )}
      </Field>
      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th>Type</th>
              <th>Most per item ($)</th>
              <th>Most per day ($)</th>
              <th>Receipt required over ($)</th>
            </tr>
          </thead>
          <tbody>
            {rows.map((r) => (
              <tr key={r.expenseType}>
                <td>{r.expenseType}</td>
                {(['maxPerItem', 'maxPerDay', 'receiptRequiredOver'] as const).map((k) => (
                  <td key={k}>
                    <input
                      type="number"
                      step="0.01"
                      min="0"
                      aria-label={`${r.expenseType}: ${humanize(k)}`}
                      value={r[k]}
                      onChange={(e) => change(r.expenseType, { [k]: e.target.value })}
                    />
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <p className="muted">
        Leave a box empty for no limit. Without a threshold, expenses over{' '}
        {rules.defaultReceiptRequiredOver.toFixed(2)} dollars need a receipt.
      </p>
      {save.error != null && <ErrorState error={save.error} />}
      <div className="row">
        <Button type="submit" variant="primary" busy={save.isPending}>
          Save rules
        </Button>
      </div>
    </form>
  )
}
