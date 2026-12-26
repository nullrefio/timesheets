import type { ReactNode } from 'react'
import { Link } from 'react-router-dom'

type IconName =
  | 'clock'
  | 'rates'
  | 'approve'
  | 'history'
  | 'invoice'
  | 'payroll'
  | 'phone'
  | 'badge'
  | 'state'
  | 'pay'
  | 'chart'
  | 'globe'
  | 'lock'
  | 'link'

/** Simple line icons (24px grid). Decorative: the card heading is the name. */
const ICONS: Record<IconName, ReactNode> = {
  clock: (
    <>
      <circle cx="12" cy="12" r="9" />
      <path d="M12 7v5l3 2" />
    </>
  ),
  rates: (
    <>
      <path d="M4 5h16v14H4z" />
      <path d="M4 10h16M9 10v9" />
    </>
  ),
  approve: (
    <>
      <circle cx="12" cy="12" r="9" />
      <path d="m8 12.5 2.8 2.8L16 9.5" />
    </>
  ),
  history: (
    <>
      <path d="M4 12a8 8 0 1 0 2.5-5.8L4 8.5" />
      <path d="M4 4v4.5h4.5M12 8v4l2.5 1.5" />
    </>
  ),
  invoice: (
    <>
      <path d="M6 3h9l3 3v15H6z" />
      <path d="M9 11h6M9 15h6M9 7h3" />
    </>
  ),
  payroll: (
    <>
      <rect x="3" y="6" width="18" height="12" rx="2" />
      <circle cx="12" cy="12" r="2.5" />
      <path d="M6 9v.01M18 15v.01" />
    </>
  ),
  phone: (
    <>
      <rect x="7" y="3" width="10" height="18" rx="2" />
      <path d="M11 18h2" />
    </>
  ),
  badge: (
    <>
      <rect x="4" y="4" width="16" height="16" rx="2" />
      <circle cx="12" cy="10" r="2.5" />
      <path d="M7.5 17c.8-2 2.4-3 4.5-3s3.7 1 4.5 3" />
    </>
  ),
  state: (
    <>
      <path d="M12 3 4 6v6c0 4.5 3.2 7.8 8 9 4.8-1.2 8-4.5 8-9V6z" />
      <path d="M9 12l2 2 4-4" />
    </>
  ),
  pay: (
    <>
      <path d="M12 3v18" />
      <path d="M16.5 7.5C15.5 6.5 14 6 12 6c-2.5 0-4 1.2-4 3s1.5 2.6 4 3 4 1.2 4 3-1.5 3-4 3c-2 0-3.7-.6-4.7-1.7" />
    </>
  ),
  chart: (
    <>
      <path d="M4 20V4M4 20h16" />
      <path d="M8 16v-4M12 16V8M16 16v-6" />
    </>
  ),
  globe: (
    <>
      <circle cx="12" cy="12" r="9" />
      <path d="M3 12h18M12 3c2.5 2.5 3.5 5.5 3.5 9S14.5 18.5 12 21c-2.5-2.5-3.5-5.5-3.5-9S9.5 5.5 12 3z" />
    </>
  ),
  lock: (
    <>
      <rect x="5" y="11" width="14" height="9" rx="2" />
      <path d="M8 11V8a4 4 0 0 1 8 0v3" />
    </>
  ),
  link: (
    <>
      <path d="M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1" />
      <path d="M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1" />
    </>
  ),
}

function FeatureIcon({ name }: { name: IconName }) {
  return (
    <span className="lp-icon-badge">
      <svg
        className="lp-icon"
        width="26"
        height="26"
        viewBox="0 0 24 24"
        fill="none"
        stroke="currentColor"
        strokeWidth="1.75"
        strokeLinecap="round"
        strokeLinejoin="round"
        aria-hidden="true"
        focusable="false"
      >
        {ICONS[name]}
      </svg>
    </span>
  )
}

interface Feature {
  title: string
  icon: IconName
  body: string
  points: string[]
}

const FEATURES: Feature[] = [
  {
    title: 'Shifts, on-call and expenses',
    icon: 'clock',
    body: 'Clinicians record what they worked as they work it, on a week view built for a phone.',
    points: [
      'Regular shifts, on-call time, call-back time, flat per-shift and flat per-day work.',
      'Unpaid breaks are taken off, so paid time is what was actually worked.',
      'Expenses with a type, an amount and an attached receipt, kept on the same timesheet.',
      'A week stays a draft until the clinician submits it.',
    ],
  },
  {
    title: 'Rate cards and overtime rules',
    icon: 'rates',
    body: 'Each assignment carries its own rates and its own overtime rule, so the right pay is applied without anyone doing the sums.',
    points: [
      'Regular, overtime, double-time, holiday, on-call, call-back and flat rates, each with a pay rate and a bill rate.',
      'Rates have effective dates; a shift uses the rate in force the day it starts.',
      'Overtime rule per assignment: none, weekly over 40 hours, or California daily and seventh-day.',
      'Facility holiday calendars raise eligible shifts to the holiday rate when it is higher.',
    ],
  },
  {
    title: 'Approval, with or without an account',
    icon: 'approve',
    body: 'Facilities approve the hours they are about to be billed for, and the platform keeps the request moving.',
    points: [
      'An approval queue for facility approvers who sign in.',
      'A private emailed link that approves one timesheet: it works once and expires after seven days.',
      'Reminders when a timesheet has been waiting, so approvals do not stall quietly.',
      'Rejecting sends the week back to the clinician.',
    ],
  },
  {
    title: 'Corrections that keep the history',
    icon: 'history',
    body: 'Approved time is never edited in place, so what was approved is always what is on record.',
    points: [
      'A correction reverses the old entry and replaces it, with a reason.',
      'The correction is approved again like any other time.',
      'After invoicing, a correction shows up on the next invoice as a credit or debit line.',
    ],
  },
  {
    title: 'Invoices to facilities',
    icon: 'invoice',
    body: 'Approved time turns into a facility invoice at the bill rate, built from the same lines that drive pay.',
    points: [
      'Draft an invoice, review it, then issue it after a confirmation that says what will happen.',
      'Gap-free invoice numbers, assigned only at issue and never on a draft.',
      'Invoiced time is locked.',
      'A PDF of the invoice to preview and send.',
    ],
  },
  {
    title: 'Payroll export',
    icon: 'payroll',
    body: 'The same approved lines, at the pay rate, go to payroll in batches.',
    points: [
      'Build a payroll batch from approved time and export it as a documented CSV.',
      'Gross hours and amounts only: tax, withholding and payment stay with your payroll provider.',
      'Because invoice and payroll share one source, they cannot disagree about the hours.',
    ],
  },
  {
    title: 'Less typing: clock in and read paper timesheets',
    icon: 'phone',
    body: 'Hours get into the system the way people actually work.',
    points: [
      'A clinician can clock in and out from the week view; the shift, and any unpaid break, is created for them.',
      'A facility’s paper timesheet can be uploaded and kept with the week. When it can be read, its hours are offered as unsaved rows to check and correct before anything is saved.',
      'Text messages and emails prompt the week to be submitted and the approval to be given, with a short link in the text.',
    ],
  },
  {
    title: 'Credentials gate the week',
    icon: 'badge',
    body: 'A lapsed licence is found before the invoice, not after.',
    points: [
      'Licences and certificates are kept per clinician with their dates and the document.',
      'Each facility, and each assignment, lists the credentials it requires; a state licence must be for the facility’s state.',
      'Depending on the facility’s setting, a gap blocks the submit or is shown to the approver as a warning.',
      'Facility approvers see whether each clinician’s credentials are in order, expiring or need attention, without seeing any documents.',
    ],
  },
  {
    title: 'State overtime presets',
    icon: 'state',
    body: 'Overtime is a published rule, not a spreadsheet habit.',
    points: [
      'Ready-made presets with their thresholds and a worked example each, on the Pay rules page.',
      'A facility in a state starts with that state’s preset, and the page says why.',
    ],
  },
  {
    title: 'Payroll exports and online payment',
    icon: 'pay',
    body: 'The same approved lines can leave in the format the next system expects.',
    points: [
      'A documented payroll CSV, and a file in ADP’s paydata import format for W-2 clinicians.',
      'A facility can pay an invoice online by card or bank transfer, and the payment is recorded against the invoice on its own.',
      'Invoices can be sent to QuickBooks Online when it is connected.',
    ],
  },
  {
    title: 'Pay, earnings and the owner’s view',
    icon: 'chart',
    body: 'Everyone sees the figures their role is allowed to see.',
    points: [
      'Clinicians see their own gross pay: this week, the last pay, the year to date and the next pay date.',
      'Facility approvers get a home page with spend by week and unit, open invoices, who is on assignment and what is waiting for approval.',
      'Account managers and owners see margin, a cash forecast and the weeks at risk, and the owner gets a one-page digest by email on Monday.',
      'Every change to rates, rules and approved time is kept in an audit trail.',
    ],
  },
  {
    title: 'Facilities, time zones and weeks',
    icon: 'globe',
    body: 'Time is handled the way assignments actually run: in the facility’s own zone.',
    points: [
      'Shifts are stored as exact instants and filed by the facility’s local date.',
      'Overnight shifts and daylight-saving changes count correctly.',
      'Each facility sets its own week-start day, holiday calendar and approvers.',
    ],
  },
  {
    title: 'Roles and access',
    icon: 'lock',
    body: 'People see and do only what their role allows, enforced by the API, not just the screen.',
    points: [
      'Agency roles: admin, billing, payroll, account manager and viewer.',
      'Clinicians record their own time; facility approvers approve it.',
      'Signing in is by email and password, and a lack of permission explains itself rather than showing a blank page.',
    ],
  },
  {
    title: 'Connected to the rest of the stack',
    icon: 'link',
    body: 'Assignments do not have to be typed in twice.',
    points: [
      'Placements can be imported from HireHub as assignments.',
      'A documented REST and JSON API, with an OpenAPI contract the website is generated from.',
    ],
  },
]

export default function WhatItDoes() {
  return (
    <article className="prose stack">
      <h1>What it does</h1>
      <p className="lp-lede">
        Timesheets covers the whole path from a shift worked to an invoice sent and a payroll file
        exported. Here is what is in each part.
      </p>
      <div className="feature-grid">
        {FEATURES.map((f) => (
          <section
            key={f.title}
            className="card stack feature-card"
            aria-labelledby={slug(f.title)}
          >
            <div className="feature-head">
              <FeatureIcon name={f.icon} />
              <h2 id={slug(f.title)}>{f.title}</h2>
            </div>
            <p>{f.body}</p>
            <ul>
              {f.points.map((p) => (
                <li key={p}>{p}</li>
              ))}
            </ul>
          </section>
        ))}
      </div>
      <div className="state">
        <b>What it does not do.</b> It calculates gross hours and amounts only. Tax, withholding and
        payment belong to your payroll provider and accounting system.
      </div>
      <p>
        Next: <Link to="/how-it-works">how it works</Link>,{' '}
        <Link to="/pay-rules">how pay is calculated</Link>, or{' '}
        <Link to="/why">why you need it</Link>.
      </p>
    </article>
  )
}

function slug(title: string) {
  return 'f-' + title.toLowerCase().replace(/[^a-z]+/g, '-')
}
