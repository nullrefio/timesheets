import { NavLink, Outlet, Link } from 'react-router-dom'
import { useAuth } from '../auth/auth'
import { Logo } from './Logo'
import { Sidebar } from './Sidebar'
import { ThemeToggle } from './ThemeToggle'

const NULLREF_PRODUCTS: { href: string; name: string; note: string }[] = [
  { href: 'https://hirehub.cc', name: 'HireHub', note: 'applicant tracking' },
  { href: 'https://credentialvault.cc', name: 'Credential Vault', note: 'clinician credentialing' },
  { href: 'https://npidata.cc', name: 'NPI Data', note: 'free provider look-up and open API' },
]

export function Layout() {
  const { signedIn } = useAuth()
  const content = (
    <>
      <main id="main">
        <Outlet />
      </main>
      <footer className="foot">
        <div className="foot-grid">
          <div className="foot-about">
            <Link to="/" className="brand" aria-label="Timesheets home">
              <Logo />
              <span>Timesheets</span>
            </Link>
            <p>
              Time capture, approval, invoicing and payroll export for locums and travel
              assignments. One approved record of the hours, so the invoice and the pay always
              agree.
            </p>
            {!signedIn && (
              <p>
                <Link to="/login" className="foot-cta">
                  Open the live demo
                </Link>
              </p>
            )}
          </div>
          <div>
            <h2>Learn more</h2>
            <ul>
              <li>
                <Link to="/about">Overview</Link>
              </li>
              <li>
                <Link to="/what-it-does">What it does</Link>
              </li>
              <li>
                <Link to="/how-it-works">How it works</Link>
              </li>
              <li>
                <Link to="/demo">Watch the demo</Link>
              </li>
              <li>
                <Link to="/why">Why you need it</Link>
              </li>
              <li>
                <Link to="/pay-rules">How pay is calculated</Link>
              </li>
            </ul>
          </div>
          <div>
            <h2>Who it is for</h2>
            <ul className="foot-audience">
              <li>
                <b>Clinicians</b>
                <span>Log a shift from your phone and see what you are owed.</span>
              </li>
              <li>
                <b>Facility approvers</b>
                <span>Approve from a private link. No account needed.</span>
              </li>
              <li>
                <b>Agency staff</b>
                <span>Invoices and payroll built from the same approved hours.</span>
              </li>
            </ul>
          </div>
          <div>
            <h2>For developers</h2>
            <ul>
              {import.meta.env.DEV && (
                <li>
                  <a href="/api/swagger">Open API reference</a>
                </li>
              )}
              <li>REST and JSON, bearer-token sign-in</li>
              <li>Rate limited, with a typed OpenAPI contract</li>
            </ul>
          </div>
          <div>
            <h2>From Nullref.io</h2>
            <ul>
              {NULLREF_PRODUCTS.map((p) => (
                <li key={p.href}>
                  <a href={p.href} target="_blank" rel="noopener noreferrer">
                    {p.name}
                  </a>{' '}
                  <span className="foot-note">{p.note}</span>
                </li>
              ))}
            </ul>
          </div>
        </div>
        <div className="foot-fine">
          <p>
            Proof of concept: demonstration data only. Amounts are gross; tax, withholding and
            payment are handled elsewhere.
          </p>
          <p>
            &copy; {new Date().getFullYear()}{' '}
            <a href="https://nullref.io" target="_blank" rel="noopener noreferrer">
              Nullref.io
            </a>
            .
          </p>
        </div>
      </footer>
    </>
  )

  return (
    <div className={signedIn ? 'shell shell-app' : 'shell'}>
      <a className="skip" href="#main">
        Skip to content
      </a>
      {signedIn ? (
        <>
          <Sidebar />
          <div className="app-main">{content}</div>
        </>
      ) : (
        <>
          <PublicTopBar />
          {content}
        </>
      )}
    </div>
  )
}

/** The signed-out header: brand, the explanation pages, theme switch and the sign-in button. */
function PublicTopBar() {
  return (
    <header className="top">
      <Link to="/" className="brand" aria-label="Timesheets home">
        <Logo />
        <span>Timesheets</span>
      </Link>
      <nav className="nav" aria-label="Main">
        <NavLink to="/how-it-works">How it works</NavLink>
        <NavLink to="/why">Why you need it</NavLink>
        <NavLink to="/what-it-does">What it does</NavLink>
      </nav>
      <div className="who">
        <ThemeToggle />
        <Link to="/login" className="btn btn-primary btn-link btn-sm">
          Sign in
        </Link>
      </div>
    </header>
  )
}
