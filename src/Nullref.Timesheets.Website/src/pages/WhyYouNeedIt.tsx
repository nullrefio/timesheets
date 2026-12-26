import { Link } from 'react-router-dom'

const PAIRS: { problem: string; fix: string }[] = [
  {
    problem: 'Paper and spreadsheet timesheets get lost, retyped and disputed.',
    fix: 'Shifts are entered once, at the source, and every later step reads that record.',
  },
  {
    problem: 'Overtime is worked out by hand, and two people get two answers.',
    fix: 'Overtime, double time and holiday pay follow written rules, applied the same way every time.',
  },
  {
    problem: 'Facilities sit on approvals, and invoices go out late.',
    fix: 'A private approval link and reminders mean approvers do not need an account to say yes.',
  },
  {
    problem: 'The invoice and the paycheck are built separately and do not match.',
    fix: 'Both come from the same approved lines: bill rate for the invoice, pay rate for payroll.',
  },
  {
    problem: 'Someone edits approved hours and nobody can say who or why.',
    fix: 'Approved time is locked. Corrections reverse and replace with a reason, and are approved again.',
  },
  {
    problem: 'An expired licence is found after the shift has been billed.',
    fix: 'Required credentials are checked against every day worked when the week is submitted.',
  },
  {
    problem: 'Chasing a facility by phone for a signature.',
    fix: 'The approver gets the hours in a text or an email and approves from the link in it.',
  },
  {
    problem: 'Night shifts and daylight-saving changes quietly miscount hours.',
    fix: 'Times are exact instants in the facility’s own zone, so a night is 11 or 13 hours when it should be.',
  },
]

export default function WhyYouNeedIt() {
  return (
    <article className="prose stack">
      <h1>Why you need it</h1>
      <p className="lp-lede">
        Locum and travel assignments are billed by the hour, across facilities, time zones and pay
        rules. The cost of getting it wrong shows up as late invoices, short pay and arguments.
      </p>
      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th scope="col">Without it</th>
              <th scope="col">With Timesheets</th>
            </tr>
          </thead>
          <tbody>
            {PAIRS.map((p) => (
              <tr key={p.problem}>
                <td>{p.problem}</td>
                <td>{p.fix}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <p>
        See <Link to="/how-it-works">how it works</Link> or{' '}
        <Link to="/pay-rules">read the pay rules</Link>.
      </p>
    </article>
  )
}
