import { useState } from 'react'
import type { FormEvent } from 'react'
import { useSearchParams } from 'react-router-dom'
import {
  useAccountManagers,
  useAssignment,
  useAssignments,
  useCreateRateCard,
  useDeleteRateCard,
  useGsaLimit,
  useRateCards,
  useUpdateAssignment,
} from '../lib/queries'
import type {
  AccountManager,
  Assignment,
  GsaLimit,
  RateType,
  SaveRateCard,
  StipendUnit,
} from '../lib/api'
import { assignmentBody } from '../lib/assignments'
import { useAuth } from '../auth/auth'
import { AuditPanel } from '../components/AuditTrail'
import { OvertimePanel } from '../components/OvertimePanel'
import { ShiftPatterns } from '../components/ShiftPatterns'
import { formatDate, formatMoney, humanize, todayIso } from '../lib/format'
import { StatusBadge } from '../components/StatusBadge'
import {
  PageHeader,
  Button,
  Card,
  ConfirmDialog,
  EmptyState,
  ErrorState,
  Field,
  InfoDialog,
} from '../components/ui'
import { SkeletonRows } from '../components/Skeletons'
import { Pager } from '../components/Pager'
import { usePaging } from '../lib/paging'

const RATE_TYPES: RateType[] = [
  'Regular',
  'Overtime',
  'DoubleTime',
  'Holiday',
  'OnCall',
  'CallBack',
  'FlatShift',
  'FlatDay',
  'MealsStipend',
  'HousingStipend',
  'PerDiem',
]

type SectionKey = 'details' | 'hourly' | 'callflat' | 'stipends'
const SECTIONS: { key: SectionKey; label: string; types: RateType[] }[] = [
  { key: 'details', label: 'Details', types: [] },
  { key: 'hourly', label: 'Hourly', types: ['Regular', 'Overtime', 'DoubleTime', 'Holiday'] },
  {
    key: 'callflat',
    label: 'Call and flat',
    types: ['OnCall', 'CallBack', 'FlatShift', 'FlatDay'],
  },
  { key: 'stipends', label: 'Stipends', types: ['MealsStipend', 'HousingStipend', 'PerDiem'] },
]

const STIPENDS: RateType[] = ['MealsStipend', 'HousingStipend', 'PerDiem']
const DEFAULT_UNIT: Record<string, StipendUnit> = {
  MealsStipend: 'Day',
  HousingStipend: 'Week',
  PerDiem: 'Day',
}

/** The federal maximum for one stipend line: meals against M&IE, housing against lodging, per diem against both; a week is seven days. */
function gsaMaximum(type: RateType, unit: StipendUnit, limit: GsaLimit): number {
  const perDay =
    type === 'MealsStipend'
      ? limit.mealsAndIncidentals
      : type === 'HousingStipend'
        ? limit.lodging
        : limit.lodging + limit.mealsAndIncidentals
  return unit === 'Week' ? perDay * 7 : perDay
}

export default function Assignments() {
  const paging = usePaging()
  const assignments = useAssignments(paging.query)
  const { can } = useAuth()
  const [params] = useSearchParams()
  // The overview's "Extend" link arrives with the assignment already open.
  const [selected, setSelected] = useState<string | null>(params.get('select'))
  const [ratesOpen, setRatesOpen] = useState(params.get('select') !== null)
  const managers = useAccountManagers()
  const update = useUpdateAssignment()
  // A link can open an assignment that is not on this page, so it is fetched by itself when the page does not hold it.
  const onPage = assignments.data?.items.find((a) => a.assignmentId === selected)
  const single = useAssignment(selected && assignments.data && !onPage ? selected : '')
  const selectedAssignment = onPage ?? single.data

  return (
    <div className="stack">
      <PageHeader title="Assignments" />
      <Card>
        {assignments.isPending && <SkeletonRows label="Loading assignments..." />}
        {assignments.isError && (
          <ErrorState error={assignments.error} retry={() => void assignments.refetch()} />
        )}
        {assignments.data &&
          (assignments.data.items.length === 0 ? (
            <EmptyState>No assignments yet.</EmptyState>
          ) : (
            <>
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Clinician</th>
                      <th>Facility</th>
                      <th>Dates</th>
                      <th>Overtime</th>
                      <th>Account manager</th>
                      <th>Status</th>
                      <th>
                        <span className="skip">Rates</span>
                      </th>
                    </tr>
                  </thead>
                  <tbody>
                    {assignments.data.items.map((a) => (
                      <AssignmentRow
                        key={a.assignmentId}
                        a={a}
                        onRates={() => {
                          setSelected(a.assignmentId)
                          setRatesOpen(true)
                        }}
                        managers={can('AssignmentManage') ? (managers.data ?? []) : null}
                        saving={update.isPending}
                        onManager={(userId) =>
                          update.mutate({
                            id: a.assignmentId,
                            body: assignmentBody(a, { accountManagerUserId: userId }),
                          })
                        }
                      />
                    ))}
                  </tbody>
                </table>
              </div>
              <Pager page={assignments.data} onPage={paging.setPage} onSize={paging.setSize} />
            </>
          ))}
        {update.isError && <ErrorState error={update.error} />}
      </Card>
      {selectedAssignment && <OvertimePanel key={selected} assignment={selectedAssignment} />}
      {selected && ratesOpen && (
        <InfoDialog title="Rate cards" onClose={() => setRatesOpen(false)}>
          <RateCards assignmentId={selected} />
        </InfoDialog>
      )}
      {selected && can('AuditView') && <AuditPanel kind="Assignment" id={selected} />}
      {selected && can('AssignmentManage') && (
        <Card title="Shift patterns">
          <ShiftPatterns assignmentId={selected} />
        </Card>
      )}
    </div>
  )
}

function AssignmentRow({
  a,
  onRates,
  managers,
  saving,
  onManager,
}: {
  a: Assignment
  onRates: () => void
  /** The people it can be given to; null when the caller may not change it. */
  managers: AccountManager[] | null
  saving: boolean
  onManager: (userId: string | null) => void
}) {
  return (
    <tr>
      <td>{a.clinicianName}</td>
      <td>{a.facilityName}</td>
      <td>
        {formatDate(a.startDate)} to {formatDate(a.endDate)}
      </td>
      <td>{humanize(a.overtimeRule)}</td>
      <td>
        {managers ? (
          <select
            aria-label={`Account manager for ${a.clinicianName} at ${a.facilityName}`}
            value={a.accountManagerUserId ?? ''}
            disabled={saving}
            onChange={(e) => onManager(e.target.value || null)}
          >
            <option value="">Unassigned</option>
            {managers.map((m) => (
              <option key={m.userId} value={m.userId}>
                {m.name}
              </option>
            ))}
          </select>
        ) : (
          (a.accountManagerName ?? 'Unassigned')
        )}
      </td>
      <td>
        <StatusBadge status={a.status} />
      </td>
      <td>
        <Button variant="quiet" aria-haspopup="dialog" onClick={onRates}>
          Rates
        </Button>
      </td>
    </tr>
  )
}

function RateCards({ assignmentId }: { assignmentId: string }) {
  const { can } = useAuth()
  const cards = useRateCards(assignmentId)
  const create = useCreateRateCard()
  const remove = useDeleteRateCard()
  const manage = can('RateCardManage')
  const [adding, setAdding] = useState(false)
  const [section, setSection] = useState<SectionKey>('details')
  const [missingFrom, setMissingFrom] = useState(false)
  const [toDelete, setToDelete] = useState<string | null>(null)
  const [name, setName] = useState('')
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [pay, setPay] = useState<Record<string, string>>({})
  const [bill, setBill] = useState<Record<string, string>>({})
  const [unit, setUnit] = useState<Record<string, StipendUnit>>({})
  const gsa = useGsaLimit(assignmentId, from || todayIso(), adding && manage)

  function submit(event: FormEvent) {
    event.preventDefault()
    if (!from) {
      setSection('details')
      setMissingFrom(true)
      return
    }
    setMissingFrom(false)
    const lines = RATE_TYPES.filter((t) => pay[t] || bill[t]).map((rateType) => ({
      rateType,
      payRate: Number(pay[rateType]) || 0,
      billRate: Number(bill[rateType]) || 0,
      stipendUnit: STIPENDS.includes(rateType) ? (unit[rateType] ?? DEFAULT_UNIT[rateType]) : null,
    }))
    const body: SaveRateCard = {
      name: name.trim() || null,
      effectiveFrom: from,
      effectiveTo: to || null,
      lines,
    }
    create.mutate({ assignmentId, body }, { onSuccess: () => setAdding(false) })
  }

  return (
    <div className="stack">
      {manage && !adding && (
        <div className="row row-end">
          <Button
            variant="primary"
            onClick={() => {
              setSection('details')
              setAdding(true)
            }}
          >
            Add rate card
          </Button>
        </div>
      )}
      {adding && (
        <form className="stack" noValidate onSubmit={submit}>
          <div role="tablist" aria-label="Rate card sections" className="tabs">
            {SECTIONS.map((sec) => (
              <button
                key={sec.key}
                role="tab"
                type="button"
                aria-selected={section === sec.key}
                onClick={() => setSection(sec.key)}
              >
                {sec.label}
              </button>
            ))}
          </div>
          {section === 'details' && (
            <div className="form-grid">
              <Field label="Name">
                {(id) => <input id={id} value={name} onChange={(e) => setName(e.target.value)} />}
              </Field>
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
              <Field label="Effective to (optional)">
                {(id) => (
                  <input id={id} type="date" value={to} onChange={(e) => setTo(e.target.value)} />
                )}
              </Field>
            </div>
          )}
          {section !== 'details' && (
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Rate</th>
                    <th>Pay</th>
                    <th>Bill</th>
                  </tr>
                </thead>
                <tbody>
                  {SECTIONS.find((sec) => sec.key === section)?.types.map((t) => (
                    <tr key={t}>
                      <td>
                        {humanize(t)}
                        {STIPENDS.includes(t) && (
                          <select
                            aria-label={`${humanize(t)} unit`}
                            value={unit[t] ?? DEFAULT_UNIT[t]}
                            onChange={(e) =>
                              setUnit({ ...unit, [t]: e.target.value as StipendUnit })
                            }
                          >
                            <option value="Day">per day</option>
                            <option value="Week">per week</option>
                          </select>
                        )}
                      </td>
                      <td>
                        <input
                          aria-label={`${humanize(t)} pay rate`}
                          type="number"
                          min={0}
                          step="0.01"
                          value={pay[t] ?? ''}
                          onChange={(e) => setPay({ ...pay, [t]: e.target.value })}
                        />
                        {STIPENDS.includes(t) &&
                          gsa.data &&
                          Number(pay[t]) > gsaMaximum(t, unit[t] ?? DEFAULT_UNIT[t], gsa.data) && (
                            <span className="badge badge-warning">
                              Above the GSA maximum of{' '}
                              {formatMoney(gsaMaximum(t, unit[t] ?? DEFAULT_UNIT[t], gsa.data))}
                            </span>
                          )}
                      </td>
                      <td>
                        <input
                          aria-label={`${humanize(t)} bill rate`}
                          type="number"
                          min={0}
                          step="0.01"
                          value={bill[t] ?? ''}
                          onChange={(e) => setBill({ ...bill, [t]: e.target.value })}
                        />
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
          {section === 'hourly' && (
            <p className="muted">
              Overtime and double time default to 1.5 and 2 times Regular when left blank.
            </p>
          )}
          {section === 'stipends' && (
            <>
              <p className="muted">
                A stipend is paid for each day with a worked shift, or for each week with one
                (prorated for a partial first or last week), and is marked non-taxable on the
                payroll export.
              </p>
              {gsa.data && (
                <p className="muted">
                  {gsa.data.isStandardRate
                    ? `GSA FY${gsa.data.fiscalYear} standard rate`
                    : `GSA FY${gsa.data.fiscalYear} max for ${gsa.data.locality}`}
                  : lodging {formatMoney(gsa.data.lodging)} a night / M&amp;IE{' '}
                  {formatMoney(gsa.data.mealsAndIncidentals)} a day. A stipend above these is
                  allowed but is flagged.
                </p>
              )}
            </>
          )}
          {missingFrom && (
            <p role="alert" className="muted">
              Enter an effective from date on the Details tab.
            </p>
          )}
          {create.isError && <ErrorState error={create.error} />}
          <div className="row row-end">
            <Button onClick={() => setAdding(false)}>Cancel</Button>
            <Button type="submit" variant="primary" busy={create.isPending}>
              Save rate card
            </Button>
          </div>
        </form>
      )}
      {!adding && cards.isPending && (
        <Card>
          <SkeletonRows rows={3} label="Loading rate cards..." />
        </Card>
      )}
      {!adding && cards.isError && (
        <ErrorState error={cards.error} retry={() => void cards.refetch()} />
      )}
      {remove.isError && <ErrorState error={remove.error} />}
      {!adding &&
        cards.data &&
        (cards.data.length === 0 ? (
          <EmptyState>
            No rate cards. Timesheets cannot be approved without a Regular rate.
          </EmptyState>
        ) : (
          cards.data.map((c) => (
            <div key={c.rateCardId} className="stack">
              <div className="row row-between">
                <strong>
                  {c.name ?? 'Rate card'}: from {formatDate(c.effectiveFrom)}
                  {c.effectiveTo ? ` to ${formatDate(c.effectiveTo)}` : ''}
                </strong>
                {manage && (
                  <Button variant="quiet" onClick={() => setToDelete(c.rateCardId)}>
                    Delete
                  </Button>
                )}
              </div>
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Rate</th>
                      <th className="num">Pay</th>
                      <th className="num">Bill</th>
                    </tr>
                  </thead>
                  <tbody>
                    {c.lines.map((l) => (
                      <tr key={l.rateType}>
                        <td>
                          {humanize(l.rateType)}
                          {l.stipendUnit && ` (per ${l.stipendUnit.toLowerCase()})`}
                        </td>
                        <td className="num">{l.payRate == null ? '' : formatMoney(l.payRate)}</td>
                        <td className="num">{l.billRate == null ? '' : formatMoney(l.billRate)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          ))
        ))}
      <ConfirmDialog
        open={toDelete !== null}
        title="Delete this rate card?"
        consequence={
          <p>
            Weeks calculated from it keep their stored amounts, but new calculations will not use
            it. This cannot be undone.
          </p>
        }
        confirmLabel="Delete rate card"
        danger
        busy={remove.isPending}
        onCancel={() => setToDelete(null)}
        onConfirm={() =>
          toDelete &&
          remove.mutate(
            { assignmentId, rateCardId: toDelete },
            { onSettled: () => setToDelete(null) },
          )
        }
      />
    </div>
  )
}
