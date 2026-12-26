import { BOARD_STATUSES } from '../lib/board'
import { humanize } from '../lib/format'

const CARDS_PER_COLUMN = [3, 2, 1, 2, 2]

/** Placeholder board shown while timesheets load: same columns and card shapes, so the layout doesn't jump. */
export function BoardSkeleton() {
  return (
    <div className="board" role="status" aria-live="polite" aria-busy="true">
      <span className="sr-only">Loading timesheets...</span>
      {BOARD_STATUSES.map((status, i) => (
        <section
          key={status}
          className="bcol"
          aria-hidden="true"
          style={{ ['--col' as string]: `var(--color-status-${status.toLowerCase()})` }}
        >
          <header className="bcol-head">
            <div className="bcol-title">
              <h2>{humanize(status)}</h2>
              <span className="skel skel-line" style={{ width: '1.5rem' }} />
            </div>
            <span className="skel skel-line" style={{ width: '60%' }} />
            <span className="bcol-fill" />
          </header>
          <div className="bcol-body">
            {Array.from({ length: CARDS_PER_COLUMN[i] ?? 2 }, (_, n) => (
              <div key={n} className="bcard skel-card">
                <span className="skel skel-line" style={{ width: '70%' }} />
                <span className="skel skel-line" style={{ width: '90%' }} />
                <span className="skel skel-line" style={{ width: '45%' }} />
              </div>
            ))}
          </div>
        </section>
      ))}
    </div>
  )
}
