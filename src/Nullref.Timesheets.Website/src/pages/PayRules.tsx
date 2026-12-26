import { useState, type KeyboardEvent } from 'react'
import { Link } from 'react-router-dom'
import { OvertimeExample } from '../components/OvertimeExample'
import { SkeletonRows } from '../components/Skeletons'
import { ErrorState } from '../components/ui'
import type { OvertimeRule } from '../lib/api'
import { useOvertimeRules } from '../lib/queries'

export default function PayRules() {
  const rules = useOvertimeRules()

  return (
    <article className="prose stack">
      <h1>How pay is calculated</h1>
      <p className="lp-lede">
        The pay engine turns one approved timesheet into gross lines. It works in whole minutes and
        never rounds hours before the amount is computed.
      </p>

      <section className="card stack pay-section" aria-labelledby="shift-types">
        <h2 id="shift-types">Shift types</h2>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th scope="col">Shift type</th>
                <th scope="col">Counts toward overtime</th>
                <th scope="col">Paid at</th>
              </tr>
            </thead>
            <tbody>
              <tr>
                <td>Regular</td>
                <td>Yes</td>
                <td>Regular, overtime, double-time or holiday rate</td>
              </tr>
              <tr>
                <td>On call</td>
                <td>No</td>
                <td>On-call rate per hour</td>
              </tr>
              <tr>
                <td>Call back</td>
                <td>No</td>
                <td>Call-back rate per hour</td>
              </tr>
              <tr>
                <td>Flat shift</td>
                <td>No</td>
                <td>Flat rate, one unit per shift</td>
              </tr>
              <tr>
                <td>Flat day</td>
                <td>No</td>
                <td>Flat rate, one unit per day with a flat-day shift</td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>

      <section className="card stack pay-section" aria-labelledby="overtime-rules">
        <h2 id="overtime-rules">Overtime rules</h2>
        <p>
          The rule is chosen per assignment, starting from the state the facility is in. Each rule
          below is worked out by the same code that pays the timesheet.
        </p>
        {rules.isPending && <SkeletonRows rows={3} label="Loading the overtime rules..." />}
        {rules.isError && <ErrorState error={rules.error} retry={() => void rules.refetch()} />}
        {rules.data && rules.data.length > 0 && <RuleTabs rules={rules.data} />}
      </section>

      <section className="card stack pay-section" aria-labelledby="holidays-rates">
        <h2 id="holidays-rates">Holidays, rates and time</h2>
        <ul>
          <li>
            A regular shift that starts on a facility holiday is paid at the higher of its normal
            class rate and the holiday rate.
          </li>
          <li>
            Each shift uses the rate in force on the day it starts. A rate change never applies
            mid-shift.
          </li>
          <li>
            A shift belongs to the week and the day it starts, in the facility&rsquo;s time zone.
            Nothing is split at midnight.
          </li>
          <li>
            Paid time is elapsed time minus unpaid breaks, so a daylight-saving change makes a night
            11 or 13 hours, not 12.
          </li>
        </ul>
      </section>

      <p className="muted">Taxes, withholding and payment are outside this system.</p>
      <p>
        Back to <Link to="/how-it-works">how it works</Link>.
      </p>
    </article>
  )
}

/** One tab per overtime rule, so only the chosen rule and its worked example take up room. */
function RuleTabs({ rules }: { rules: OvertimeRule[] }) {
  const [selected, setSelected] = useState(rules[0].rule)
  const index = Math.max(
    0,
    rules.findIndex((r) => r.rule === selected),
  )
  const rule = rules[index]

  const onKeyDown = (e: KeyboardEvent<HTMLButtonElement>) => {
    const step = e.key === 'ArrowRight' ? 1 : e.key === 'ArrowLeft' ? -1 : 0
    const target =
      e.key === 'Home'
        ? 0
        : e.key === 'End'
          ? rules.length - 1
          : step !== 0
            ? (index + step + rules.length) % rules.length
            : -1
    if (target < 0) return
    e.preventDefault()
    setSelected(rules[target].rule)
    document.getElementById(`rule-tab-${rules[target].rule}`)?.focus()
  }

  return (
    <div className="stack">
      <div role="tablist" aria-label="Overtime rules" className="tabs tabs-wrap">
        {rules.map((r) => (
          <button
            key={r.rule}
            id={`rule-tab-${r.rule}`}
            role="tab"
            type="button"
            aria-selected={r.rule === rule.rule}
            aria-controls="rule-panel"
            tabIndex={r.rule === rule.rule ? 0 : -1}
            onClick={() => setSelected(r.rule)}
            onKeyDown={onKeyDown}
          >
            {r.name}
          </button>
        ))}
      </div>
      <section
        id="rule-panel"
        role="tabpanel"
        aria-labelledby={`rule-tab-${rule.rule}`}
        className="stack"
      >
        <h3>{rule.name}</h3>
        <p>{rule.summary}</p>
        <ul>
          {rule.thresholds.map((t) => (
            <li key={t}>{t}</li>
          ))}
        </ul>
        <OvertimeExample rule={rule} />
      </section>
    </div>
  )
}
