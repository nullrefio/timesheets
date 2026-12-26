import { useState } from 'react'
import type { FormEvent } from 'react'
import { useAuth } from '../auth/auth'
import type { Clinician, PayrollExportSetting } from '../lib/api'
import {
  useClinicians,
  usePayrollExportSetting,
  useSavePayrollExportSetting,
  useUpdateClinician,
} from '../lib/queries'
import { SkeletonRows } from '../components/Skeletons'
import { useToast } from '../components/toastContext'
import { Button, Card, EmptyState, ErrorState, Field, PageHeader } from '../components/ui'

/** What payroll files say about the company, the code for each kind of pay, and each employee's number at the provider. */
export default function PayrollSettings() {
  const { can } = useAuth()
  const setting = usePayrollExportSetting()
  return (
    <div className="stack">
      <PageHeader
        title="Payroll settings"
        subtitle="These fill in the ADP and contractor files. Change them here; nothing already exported changes."
      />
      {setting.isPending && <SkeletonRows label="Loading payroll settings..." />}
      {setting.isError && <ErrorState error={setting.error} retry={() => void setting.refetch()} />}
      {setting.data && <SettingsForm setting={setting.data} manage={can('PayrollManage')} />}
      {can('ClinicianView') && <FileNumbers manage={can('ClinicianManage')} />}
    </div>
  )
}

function SettingsForm({ setting, manage }: { setting: PayrollExportSetting; manage: boolean }) {
  const save = useSavePayrollExportSetting()
  const toast = useToast()
  const [company, setCompany] = useState(setting.companyCode)
  const [prefix, setPrefix] = useState(setting.batchIdPrefix)
  const [contractor, setContractor] = useState(setting.contractorAccount)
  const [expense, setExpense] = useState(setting.expenseAccount)
  const [frequency, setFrequency] = useState(setting.payFrequency)
  const [anchor, setAnchor] = useState(setting.payAnchorDate ?? '')
  const [codes, setCodes] = useState(() =>
    Object.fromEntries(setting.codes.map((c) => [c.key, c.code])),
  )

  function submit(e: FormEvent) {
    e.preventDefault()
    save.mutate(
      {
        companyCode: company,
        batchIdPrefix: prefix,
        contractorAccount: contractor,
        expenseAccount: expense,
        payFrequency: frequency,
        payAnchorDate: frequency === 'Unknown' || anchor === '' ? null : anchor,
        codes: setting.codes.map((c) => ({ key: c.key, code: codes[c.key] ?? '' })),
      },
      { onSuccess: () => toast.show('Saved.') },
    )
  }

  const text = (
    label: string,
    value: string,
    set: (v: string) => void,
    hint?: string,
    max = 10,
  ) => (
    <Field label={label} hint={hint}>
      {(id) => (
        <input
          id={id}
          value={value}
          maxLength={max}
          disabled={!manage}
          onChange={(e) => set(e.target.value)}
        />
      )}
    </Field>
  )

  return (
    <form className="stack" onSubmit={submit}>
      <Card title="Company">
        <div className="form-grid">
          {text('ADP company code', company, setCompany, 'Two or three letters or digits.')}
          {text(
            'Batch id prefix',
            prefix,
            setPrefix,
            'Starts every batch id in the file. Up to four.',
          )}
          {text(
            'Bill account for contractor time',
            contractor,
            setContractor,
            'Blank uses "Contract Labor".',
            100,
          )}
          {text(
            'Bill account for contractor expenses',
            expense,
            setExpense,
            'Blank uses "Reimbursed Expenses".',
            100,
          )}
        </div>
      </Card>
      <Card title="Pay schedule">
        <p className="muted">
          When clinicians are paid. Clinicians see the next pay date on their earnings page.
        </p>
        <div className="form-grid">
          <Field label="How often">
            {(id) => (
              <select
                id={id}
                value={frequency}
                disabled={!manage}
                onChange={(e) => setFrequency(e.target.value as typeof frequency)}
              >
                <option value="Unknown">Not set</option>
                <option value="Weekly">Every week</option>
                <option value="BiWeekly">Every two weeks</option>
                <option value="SemiMonthly">Twice a month (15th and last day)</option>
              </select>
            )}
          </Field>
          {(frequency === 'Weekly' || frequency === 'BiWeekly') && (
            <Field label="A pay date" hint="Any real pay date; later ones are counted from it.">
              {(id) => (
                <input
                  id={id}
                  type="date"
                  value={anchor}
                  disabled={!manage}
                  onChange={(e) => setAnchor(e.target.value)}
                />
              )}
            </Field>
          )}
        </div>
        {setting.nextPayDate && <p className="muted">Next pay date: {setting.nextPayDate}.</p>}
      </Card>
      <Card title="Codes for each kind of pay">
        <p className="muted">
          Regular and overtime hours go in ADP&apos;s own columns and need no code. Every other kind
          of pay needs the code you set up in ADP; leave one blank and a batch that uses it will not
          export.
        </p>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Kind of pay</th>
                <th>Written as</th>
                <th>Code</th>
              </tr>
            </thead>
            <tbody>
              {setting.codes.map((c) => (
                <tr key={c.key}>
                  <td>{c.label}</td>
                  <td>{c.slot === 'Hours' ? 'Coded hours' : 'Coded earnings'}</td>
                  <td>
                    <input
                      aria-label={`Code for ${c.label}`}
                      value={codes[c.key] ?? ''}
                      maxLength={10}
                      placeholder={c.defaultCode}
                      disabled={!manage}
                      onChange={(e) => setCodes({ ...codes, [c.key]: e.target.value })}
                    />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        {save.isError && <ErrorState error={save.error} />}
        {manage && (
          <div>
            <Button type="submit" variant="primary" busy={save.isPending}>
              Save settings
            </Button>
          </div>
        )}
      </Card>
    </form>
  )
}

const toSave = (c: Clinician, payrollFileNumber: string | null) => ({
  appUserId: c.appUserId,
  firstName: c.firstName,
  lastName: c.lastName,
  email: c.email,
  phone: c.phone,
  npi: c.npi,
  workerType: c.workerType,
  isActive: c.isActive,
  payrollFileNumber,
})

function FileNumbers({ manage }: { manage: boolean }) {
  const clinicians = useClinicians()
  const update = useUpdateClinician()
  const toast = useToast()
  const [edits, setEdits] = useState<Record<string, string>>({})
  const [error, setError] = useState<unknown>(null)

  const people = (clinicians.data ?? []).filter((c) => c.workerType === 'W2' && c.isActive)
  const changed = people.filter(
    (c) => (edits[c.clinicianId] ?? c.payrollFileNumber ?? '') !== (c.payrollFileNumber ?? ''),
  )

  async function saveAll() {
    setError(null)
    try {
      for (const c of changed)
        await update.mutateAsync({
          id: c.clinicianId,
          body: toSave(c, (edits[c.clinicianId] ?? '').trim() || null),
        })
      setEdits({})
      toast.show('Saved.')
    } catch (e) {
      setError(e)
    }
  }

  return (
    <Card title="ADP file numbers">
      <p className="muted">
        Each W-2 clinician&apos;s number in ADP (&quot;File #&quot;). The ADP file cannot be written
        for anyone without one.
      </p>
      {clinicians.isPending && <SkeletonRows label="Loading clinicians..." />}
      {clinicians.isError && (
        <ErrorState error={clinicians.error} retry={() => void clinicians.refetch()} />
      )}
      {clinicians.data &&
        (people.length === 0 ? (
          <EmptyState>No active W-2 clinicians.</EmptyState>
        ) : (
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Clinician</th>
                  <th>File number</th>
                </tr>
              </thead>
              <tbody>
                {people.map((c) => (
                  <tr key={c.clinicianId}>
                    <td>
                      {c.lastName}, {c.firstName}
                    </td>
                    <td>
                      <input
                        aria-label={`File number for ${c.firstName} ${c.lastName}`}
                        value={edits[c.clinicianId] ?? c.payrollFileNumber ?? ''}
                        maxLength={20}
                        disabled={!manage}
                        onChange={(e) => setEdits({ ...edits, [c.clinicianId]: e.target.value })}
                      />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ))}
      {error != null && <ErrorState error={error} />}
      {manage && (
        <div>
          <Button
            variant="primary"
            disabled={changed.length === 0}
            busy={update.isPending}
            onClick={() => void saveAll()}
          >
            {`Save file numbers (${changed.length})`}
          </Button>
        </div>
      )}
    </Card>
  )
}
