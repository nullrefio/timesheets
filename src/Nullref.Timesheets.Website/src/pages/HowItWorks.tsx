import { Link } from 'react-router-dom'

const STEPS: { title: string; body: string }[] = [
  {
    title: 'Set up the assignment',
    body: 'Staff create the assignment for a clinician at a facility, with a rate card (regular, overtime, holiday, on-call, call-back and flat rates, each with a pay rate and a bill rate) and an overtime rule. Placements can also be imported from HireHub.',
  },
  {
    title: 'The clinician records the week',
    body: 'Shifts, on-call time and expenses go in as they happen, on a phone-first week view. Receipts can be attached to expenses. When the week is complete, the clinician submits it.',
  },
  {
    title: 'The facility approves',
    body: 'Approvers work from a queue, or approve a single timesheet from a private emailed link that expires after seven days and works once. Rejecting sends the week back to the clinician.',
  },
  {
    title: 'Pay is calculated from the rules',
    body: 'On approval, the pay engine turns shifts into lines: regular, overtime, double time, holiday, on-call and flat rates. The same lines give both a bill amount and a pay amount.',
  },
  {
    title: 'Invoice the facility, export payroll',
    body: 'Billing issues an invoice at the bill rate, with a gap-free number assigned at issue. Payroll exports a CSV at the pay rate. Once invoiced, the time is locked.',
  },
  {
    title: 'Corrections leave a trail',
    body: 'Approved time is never edited. A correction is a new entry that reverses and replaces the old one with a reason, and it goes through approval again. After invoicing, it appears on the next invoice as a credit or debit.',
  },
]

export default function HowItWorks() {
  return (
    <article className="prose stack">
      <h1>How it works</h1>
      <p className="lp-lede">
        One timesheet moves through six steps. Every step adds to the same record, so the invoice,
        the payroll export and the audit trail never disagree.
      </p>
      <ol className="steps">
        {STEPS.map((s) => (
          <li key={s.title}>
            <h2>{s.title}</h2>
            <p>{s.body}</p>
          </li>
        ))}
      </ol>
      <div className="state">
        <b>What it does not do.</b> Timesheets calculates gross hours and amounts only. Tax,
        withholding and payment belong to your payroll provider and accounting system.
      </div>
      <p>
        Next: <Link to="/pay-rules">how pay is calculated</Link>, or{' '}
        <Link to="/why">why you need it</Link>.
      </p>
    </article>
  )
}
