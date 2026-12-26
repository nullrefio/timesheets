import { useState } from 'react'
import { formatMoney } from '../lib/format'
import { roi } from '../lib/roi'
import type { RoiInputs } from '../lib/roi'

const FIELDS = [
  { key: 'clinicians', label: 'Clinicians on assignment', step: 1 },
  { key: 'timesheetsPerClinicianPerWeek', label: 'Timesheets per clinician per week', step: 1 },
  { key: 'minutesPerTimesheetToday', label: 'Minutes of admin per timesheet today', step: 1 },
  { key: 'minutesPerTimesheetTarget', label: 'Minutes per timesheet you are aiming for', step: 1 },
  { key: 'daysToInvoiceToday', label: 'Days from week end to invoice today', step: 1 },
  { key: 'daysToInvoiceTarget', label: 'Days to invoice you are aiming for', step: 1 },
  { key: 'billedPerClinicianPerWeek', label: 'Billed per clinician per week ($)', step: 1 },
] as const

type Key = (typeof FIELDS)[number]['key']

/** Example figures so the result is readable at first sight; the visitor replaces them with their own. */
const EXAMPLE: Record<Key, string> = {
  clinicians: '25',
  timesheetsPerClinicianPerWeek: '1',
  minutesPerTimesheetToday: '30',
  minutesPerTimesheetTarget: '6',
  daysToInvoiceToday: '14',
  daysToInvoiceTarget: '7',
  billedPerClinicianPerWeek: '2600',
}

/** Your own numbers in, the formula and the answer out. Starts from an example set; no average is assumed. */
export function RoiCalculator() {
  const [values, setValues] = useState<Record<Key, string>>(EXAMPLE)
  const parsed = FIELDS.map((f) => (values[f.key].trim() === '' ? NaN : Number(values[f.key])))
  const ready = parsed.every((n) => Number.isFinite(n) && n >= 0)
  const result = ready
    ? roi(Object.fromEntries(FIELDS.map((f, i) => [f.key, parsed[i]])) as unknown as RoiInputs)
    : null

  return (
    <div className="roi">
      <form className="roi-form" onSubmit={(e) => e.preventDefault()}>
        {FIELDS.map((f) => (
          <label key={f.key}>
            {f.label}
            <input
              type="number"
              inputMode="decimal"
              min={0}
              step={f.step}
              value={values[f.key]}
              onChange={(e) => setValues({ ...values, [f.key]: e.target.value })}
            />
          </label>
        ))}
      </form>
      <div className="roi-out" aria-live="polite">
        {result ? (
          <dl className="roi-results" aria-label="Your result">
            <div>
              <dt>Admin hours saved per week</dt>
              <dd>
                {result.hoursSavedPerWeek.toLocaleString('en-US', { maximumFractionDigits: 1 })}
              </dd>
              <dd className="muted">
                {result.hoursSavedPerYear.toLocaleString('en-US', { maximumFractionDigits: 0 })} a
                year
              </dd>
            </div>
            <div>
              <dt>Cash brought forward, once</dt>
              <dd>{formatMoney(result.cashBroughtForward)}</dd>
            </div>
          </dl>
        ) : (
          <p className="muted">Fill in every box to see your result.</p>
        )}
        <p className="muted roi-formula">
          Hours saved per week = clinicians × timesheets each × (minutes today − minutes aimed for)
          ÷ 60.
          <br />
          Cash brought forward = clinicians × billed each per week × (days to invoice today − days
          aimed for) ÷ 7.
          <br />
          These are your figures, not ours. A target no better than today saves nothing.
        </p>
      </div>
    </div>
  )
}
