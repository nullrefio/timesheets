import { Link } from 'react-router-dom'
import { DemoVideo } from '../components/DemoVideo'

/** The public walkthrough video page. */
export default function Demo() {
  return (
    <article className="prose stack">
      <h1>Watch the demo</h1>
      <p className="lp-lede">
        A narrated walkthrough of one timesheet from the clinician&rsquo;s week to the facility
        invoice and the payroll export, filmed on the live demonstration site.
      </p>
      <DemoVideo />
      <p className="muted">
        Everything in the video is demonstration data. Amounts are gross; tax, withholding and
        payment stay with your payroll provider and accounting system.
      </p>
      <div className="row">
        <Link to="/login" className="btn btn-primary btn-link">
          Open the live demo
        </Link>
        <Link to="/how-it-works" className="btn btn-link">
          How it works
        </Link>
      </div>
    </article>
  )
}
