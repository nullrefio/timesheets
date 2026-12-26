/** Loading placeholders that mirror the shape of the content they stand in for, so the page doesn't jump. */

function Loading({ label }: { label: string }) {
  return <span className="sr-only">{label}</span>
}

/** Rows of a table or list. */
export function SkeletonRows({
  rows = 5,
  label = 'Loading...',
}: {
  rows?: number
  label?: string
}) {
  return (
    <div role="status" aria-live="polite" aria-busy="true" className="skel-rows">
      <Loading label={label} />
      {Array.from({ length: rows }, (_, n) => (
        <span key={n} className="skel skel-row" aria-hidden="true" />
      ))}
    </div>
  )
}

/** The grid of cards used for payroll batches. */
export function SkeletonCards({
  count = 6,
  label = 'Loading...',
}: {
  count?: number
  label?: string
}) {
  return (
    <ul className="cards-grid list-plain" role="status" aria-live="polite" aria-busy="true">
      <Loading label={label} />
      {Array.from({ length: count }, (_, n) => (
        <li key={n} className="pcard" aria-hidden="true">
          <span className="skel skel-line" style={{ width: '65%' }} />
          <span className="skel skel-line" style={{ width: '40%' }} />
          <span className="skel skel-title" style={{ width: '50%' }} />
          <span className="skel skel-line" style={{ width: '85%' }} />
        </li>
      ))}
    </ul>
  )
}

/** The headline-number tiles, optionally followed by a chart-sized block. */
export function SkeletonKpis({
  count = 5,
  chart = false,
  label = 'Loading...',
}: {
  count?: number
  chart?: boolean
  label?: string
}) {
  return (
    <div role="status" aria-live="polite" aria-busy="true" className="skel-stack">
      <Loading label={label} />
      <div className="kpis" aria-hidden="true">
        {Array.from({ length: count }, (_, n) => (
          <div key={n} className="kpi skel-card">
            <span className="skel skel-line" style={{ width: '50%' }} />
            <span className="skel skel-title" style={{ width: '70%' }} />
            <span className="skel skel-line" style={{ width: '80%' }} />
          </div>
        ))}
      </div>
      {chart && <span className="skel skel-chart" aria-hidden="true" />}
    </div>
  )
}

/** A whole detail page: a heading, a few key facts, and a card of rows. */
export function SkeletonDetail({ label = 'Loading...' }: { label?: string }) {
  return (
    <div role="status" aria-live="polite" aria-busy="true" className="skel-stack">
      <Loading label={label} />
      <div aria-hidden="true" className="skel-stack">
        <span className="skel skel-heading" style={{ width: 'min(20rem, 60%)' }} />
        <div className="card skel-card">
          <span className="skel skel-line" style={{ width: '35%' }} />
          <span className="skel skel-line" style={{ width: '55%' }} />
          <span className="skel skel-line" style={{ width: '45%' }} />
        </div>
        <div className="card skel-rows">
          {Array.from({ length: 5 }, (_, n) => (
            <span key={n} className="skel skel-row" />
          ))}
        </div>
      </div>
    </div>
  )
}
