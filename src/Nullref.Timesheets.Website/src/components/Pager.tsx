import { PAGE_SIZES, rowRange } from '../lib/paging'
import type { PageInfo } from '../lib/paging'

const count = (n: number) => n.toLocaleString('en-US')

/**
 * First, previous, "Showing 26-50 of 3,214", next, last, and rows per page. It reads the paged response the API sends, so the numbers are
 * the server's. A list that fits one page at the smallest size shows nothing.
 */
export function Pager({
  page,
  onPage,
  onSize,
}: {
  page: PageInfo
  onPage: (page: number) => void
  onSize: (size: number) => void
}) {
  if (page.totalItems <= PAGE_SIZES[0]) return null
  const { from, to } = rowRange(page)
  const first = page.pageNumber <= 1
  const last = page.pageNumber >= page.totalPages
  return (
    <nav className="pager" aria-label="Pagination">
      <div className="pager-buttons">
        <button type="button" className="btn btn-sm" disabled={first} onClick={() => onPage(1)}>
          First
        </button>
        <button
          type="button"
          className="btn btn-sm"
          disabled={first}
          onClick={() => onPage(page.pageNumber - 1)}
        >
          Previous
        </button>
        <span className="pager-range" role="status">
          Showing {count(from)}-{count(to)} of {count(page.totalItems)}
        </span>
        <button
          type="button"
          className="btn btn-sm"
          disabled={last}
          onClick={() => onPage(page.pageNumber + 1)}
        >
          Next
        </button>
        <button
          type="button"
          className="btn btn-sm"
          disabled={last}
          onClick={() => onPage(page.totalPages)}
        >
          Last
        </button>
      </div>
      <label className="pager-size">
        Rows per page
        <select value={page.pageSize} onChange={(e) => onSize(Number(e.target.value))}>
          {PAGE_SIZES.map((s) => (
            <option key={s} value={s}>
              {s}
            </option>
          ))}
        </select>
      </label>
    </nav>
  )
}
