import type { OvertimeRule } from '../lib/api'
import { humanize } from '../lib/format'

const DAYS = ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun']

function hours(minutes: number): string {
  const h = Math.floor(minutes / 60)
  const m = minutes % 60
  return m === 0 ? `${h} h` : `${h} h ${m} min`
}

/** A rule's worked example, as the pay engine classified it. */
export function OvertimeExample({ rule }: { rule: OvertimeRule }) {
  const { example } = rule
  return (
    <div className="stack">
      <p>
        <b>Example.</b> {example.description}
      </p>
      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th scope="col">Shift</th>
              <th scope="col">Starts</th>
              <th scope="col" className="num">
                Length
              </th>
            </tr>
          </thead>
          <tbody>
            {example.shifts.map((s, i) => (
              <tr key={i}>
                <td>{DAYS[s.day]}</td>
                <td>{String(s.startHour).padStart(2, '0')}:00</td>
                <td className="num">{s.hours} h</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <p>
        {example.priorPeriodRegularMinutes > 0 &&
          `The first week of the period already used ${hours(example.priorPeriodRegularMinutes)} of regular time. `}
        Paid as:{' '}
        {example.result.map((l, i) => (
          <span key={l.rateType}>
            {i > 0 && ', '}
            {hours(l.minutes)} {humanize(l.rateType).toLowerCase()}
          </span>
        ))}
        .
      </p>
    </div>
  )
}
