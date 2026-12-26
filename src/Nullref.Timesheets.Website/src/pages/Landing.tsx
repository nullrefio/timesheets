import { Link } from 'react-router-dom'
import type { ReactNode } from 'react'
import { Logo } from '../components/Logo'
import { Sparkline } from '../components/charts'
import { StatusBadge } from '../components/StatusBadge'
import { EmailMockup, TextBubble } from '../components/MessageMockups'
import { RoiCalculator } from '../components/RoiCalculator'
import type { MessageSample } from '../lib/api'
import { useMessageSamples } from '../lib/queries'

const VALUE: { title: string; body: string }[] = [
  {
    title: 'Record it when it happens',
    body: 'Clinicians enter shifts, on-call and expenses from a phone, week by week. Nothing waits for the end of the month, and nothing is retyped from a paper sheet.',
  },
  {
    title: 'Approve with one tap',
    body: 'The facility gets a private, single-use link and approves the week without creating an account. Reminders go out if it sits.',
  },
  {
    title: 'Invoice and pay from the same hours',
    body: 'Approved time becomes a facility invoice at the bill rate and a payroll export at the pay rate. Both come from one record, so they cannot drift apart.',
  },
]

const PROOF: { title: string; body: string; icon: ReactNode }[] = [
  {
    title: 'The rules are written down',
    icon: (
      <>
        <path d="M6 3h9l4 4v14H6z" />
        <path d="M14 3v5h5M9 13h6M9 17h6" />
      </>
    ),
    body: 'Overtime, double time, holiday and flat rates follow a published specification, and every worked example in it is a test.',
  },
  {
    title: 'Time is handled as time',
    icon: (
      <>
        <circle cx="12" cy="12" r="9" />
        <path d="M12 7v5l3 2" />
      </>
    ),
    body: 'Shifts are stored as exact instants in the facility’s own time zone, so overnight shifts and daylight-saving changes come out right.',
  },
  {
    title: 'Approved hours are never edited',
    icon: (
      <>
        <rect x="5" y="11" width="14" height="10" rx="2" />
        <path d="M8 11V8a4 4 0 0 1 8 0v3" />
      </>
    ),
    body: 'A fix is a new entry that reverses and replaces the old one, with a reason, and it is approved again. Invoiced time is locked.',
  },
  {
    title: 'Gap-free invoice numbers',
    icon: (
      <>
        <path d="M5 9h14M5 15h14M10 4L8 20M16 4l-2 16" />
      </>
    ),
    body: 'Numbers are assigned only when an invoice is issued, in sequence, so the audit trail has no holes.',
  },
]

const AUDIENCE: { who: string; what: string }[] = [
  {
    who: 'Clinicians',
    what: 'Log shifts quickly and see exactly what has been approved and billed.',
  },
  {
    who: 'Facility approvers',
    what: 'Review and approve a week from a link, with the hours and rates in front of you.',
  },
  {
    who: 'Agency billing and payroll',
    what: 'Stop reconciling spreadsheets. Issue invoices and export payroll from approved time.',
  },
  {
    who: 'Account managers',
    what: 'See which timesheets are waiting on whom, before it becomes a late invoice.',
  },
]

/** Line icon for a guarantee. Decorative: the heading beside it is the name. */
function Icon({ children }: { children: ReactNode }) {
  return (
    <span className="lp-icon-badge">
      <svg
        className="lp-icon"
        width="28"
        height="28"
        viewBox="0 0 24 24"
        fill="none"
        stroke="currentColor"
        strokeWidth="1.75"
        strokeLinecap="round"
        strokeLinejoin="round"
        aria-hidden="true"
        focusable="false"
      >
        {children}
      </svg>
    </span>
  )
}

const DEMO_FACTS: { value: string; label: string }[] = [
  { value: '10', label: 'facilities' },
  { value: '28', label: 'clinicians' },
  { value: '12', label: 'weeks of demonstration data' },
]

/** Sample cards for the preview board. Invented demonstration people, not customers. */
const PREVIEW_COLUMNS: { status: string; cards: { name: string; role: string }[] }[] = [
  { status: 'Draft', cards: [{ name: 'Sam Okafor', role: 'RN, ICU' }] },
  {
    status: 'Submitted',
    cards: [
      { name: 'Priya Nair', role: 'CRNA' },
      { name: 'Luis Ortega', role: 'RT' },
    ],
  },
  { status: 'Approved', cards: [{ name: 'Dana Whitfield', role: 'RN, ER' }] },
  { status: 'Invoiced', cards: [{ name: 'Marcus Bell', role: 'PT' }] },
]

/** A static picture of the staff workspace: a slice of the timesheets board and a billed trend. */
function ProductPreview() {
  return (
    <div
      className="lp-preview"
      role="img"
      aria-label="Preview of the timesheets board: cards grouped by status, with a weekly billed trend. Demonstration data."
    >
      <div className="lp-preview-inner" aria-hidden="true">
        <div className="lp-preview-top">
          <b>Timesheets</b>
          <span className="lp-preview-trend">
            Billed per week
            <Sparkline
              values={[3, 4, 4, 5, 4, 6, 6, 7, 6, 8, 8, 9]}
              label="Billed per week trend"
              width={110}
              height={30}
              color="var(--color-chart-call)"
            />
          </span>
        </div>
        <div className="lp-preview-board">
          {PREVIEW_COLUMNS.map((c) => (
            <div key={c.status} className="lp-preview-col">
              <StatusBadge status={c.status} />
              {c.cards.map((card) => (
                <div key={card.name} className="lp-preview-card">
                  <b>{card.name}</b>
                  <span>{card.role}</span>
                </div>
              ))}
            </div>
          ))}
        </div>
      </div>
    </div>
  )
}

const STORY: { kind: MessageSample['kind']; who: string; caption: string }[] = [
  {
    kind: 'TimesheetReady',
    who: 'Clinician',
    caption: 'On Friday the clinician gets a text when the week has hours and no submission.',
  },
  {
    kind: 'ApprovalRequested',
    who: 'Facility approver',
    caption: 'The approver gets the hours in an email, with a private link that works once.',
  },
  {
    kind: 'TimesheetApproved',
    who: 'Clinician',
    caption: 'One tap approves it, and the clinician is told it went through.',
  },
  {
    kind: 'InvoiceIssued',
    who: 'Facility',
    caption: 'Billing issues the invoice, and the facility gets it with a Pay button.',
  },
]

/** The public home page: what the platform is and why it earns its place. */
export default function Landing() {
  const samples = useMessageSamples().data
  const sample = (kind: MessageSample['kind']) => samples?.find((x) => x.kind === kind)
  const approval = sample('ApprovalRequested')
  return (
    <div className="lp">
      <section className="lp-hero" aria-labelledby="lp-title">
        <Logo size={520} className="lp-watermark" />
        <div className="lp-hero-copy stack">
          <p className="lp-eyebrow">Timesheets for locums and travel assignments</p>
          <h1 id="lp-title">Every hour counted once. Billed and paid from the same record.</h1>
          <p className="lp-lede">
            Timesheets runs the back office of a live assignment: clinicians record shifts, the
            facility approves them, and approved time turns into an invoice and a payroll export
            with the overtime rules already applied.
          </p>
          <div className="row">
            <Link to="/login" className="btn btn-primary btn-link">
              Sign in
            </Link>
            <Link to="/how-it-works" className="btn btn-link lp-btn-ghost">
              See how it works
            </Link>
          </div>
          <dl className="lp-facts" aria-label="The demonstration data set">
            {DEMO_FACTS.map((f) => (
              <div key={f.label}>
                <dt>{f.value}</dt>
                <dd>{f.label}</dd>
              </div>
            ))}
          </dl>
        </div>
        <div className="lp-hero-visual">
          <ProductPreview />
          {approval && (
            <div className="lp-hero-messages">
              <EmailMockup sample={approval} from="Your Agency Name" />
              <TextBubble sample={approval} />
            </div>
          )}
        </div>
      </section>

      <section className="stack" aria-labelledby="lp-flow-title">
        <h2 id="lp-flow-title" className="lp-h2">
          From shift to payment, told in messages
        </h2>
        <ol className="lp-story">
          {STORY.map((step) => {
            const message = sample(step.kind)
            return (
              <li key={step.kind}>
                <p className="lp-story-caption">
                  <b>{step.who}</b>
                  <span>{step.caption}</span>
                </p>
                {message &&
                  (message.sms && step.kind === 'TimesheetReady' ? (
                    <TextBubble sample={message} />
                  ) : (
                    <EmailMockup sample={message} from="Your Agency Name" />
                  ))}
              </li>
            )
          })}
        </ol>
        <p className="muted">
          These are the real messages, produced by the same templates the product sends from, filled
          with demonstration values.
        </p>
      </section>

      <section className="stack" aria-labelledby="lp-value">
        <h2 id="lp-value" className="lp-h2">
          What it saves you
        </h2>
        <div className="lp-cards">
          {VALUE.map((v) => (
            <article key={v.title} className="card">
              <h3>{v.title}</h3>
              <p className="muted">{v.body}</p>
            </article>
          ))}
        </div>
      </section>

      <section className="lp-band stack" aria-labelledby="lp-trust">
        <h2 id="lp-trust" className="lp-h2">
          Built so the numbers hold up
        </h2>
        <div className="lp-cards lp-cards-4 lp-process">
          {PROOF.map((p) => (
            <div key={p.title} className="lp-proof">
              <Icon>{p.icon}</Icon>
              <h3>{p.title}</h3>
              <p className="muted">{p.body}</p>
            </div>
          ))}
        </div>
        <p>
          <Link to="/pay-rules">Read how pay is calculated</Link> &middot;{' '}
          <Link to="/why">Why you need it</Link>
        </p>
      </section>

      <section className="stack" aria-labelledby="lp-who">
        <h2 id="lp-who" className="lp-h2">
          Who it is for
        </h2>
        <ul className="lp-cards lp-cards-4 list-plain">
          {AUDIENCE.map((a) => (
            <li key={a.who} className="card">
              <h3>{a.who}</h3>
              <p className="muted">{a.what}</p>
            </li>
          ))}
        </ul>
      </section>

      <section className="stack" aria-labelledby="lp-roi">
        <h2 id="lp-roi" className="lp-h2">
          What it could be worth to you
        </h2>
        <p className="muted">
          The boxes start with an example so you can see how it works. Replace them with your own
          figures; the formula is on the screen.
        </p>
        <RoiCalculator />
      </section>

      <section className="lp-cta card" aria-labelledby="lp-cta-title">
        <h2 id="lp-cta-title">See it with demonstration data</h2>
        <p className="muted">
          This is a proof of concept. It calculates gross hours and amounts only; tax, withholding
          and payment stay with your payroll provider and accounting system.
        </p>
        <div className="row">
          <Link to="/login" className="btn btn-primary btn-link">
            Open the live demo
          </Link>
          <Link to="/login?demo=inbox" className="btn btn-link">
            See the inbox
          </Link>
          <Link to="/how-it-works" className="btn btn-link">
            How it works
          </Link>
          <Link to="/demo" className="btn btn-link">
            Watch the demo video
          </Link>
        </div>
      </section>
    </div>
  )
}
