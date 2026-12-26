import { useCallback } from 'react'
import { useSearchParams } from 'react-router-dom'

/** The page sizes the pager offers. The API refuses anything above the last one. */
export const PAGE_SIZES = [25, 50, 100] as const
export const DEFAULT_PAGE_SIZE = PAGE_SIZES[0]

/** The part of a paged response the pager reads. */
export interface PageInfo {
  pageNumber: number
  pageSize: number
  totalItems: number
  totalPages: number
}

export interface Sort {
  field: string
  descending: boolean
}

/** `weekStart` or `weekStart,desc`, the form the API takes and gives back in `Order`. */
export function parseOrder(order: string | null | undefined): Sort | null {
  if (!order) return null
  const [field, direction] = order.split(',')
  if (!field) return null
  return { field, descending: direction?.toLowerCase() === 'desc' }
}

export function formatOrder(sort: Sort): string {
  return sort.descending ? `${sort.field},desc` : sort.field
}

/** Clicking a heading cycles ascending, descending, then back to the page's own order (null). */
export function nextSort(current: Sort | null, field: string): Sort | null {
  if (!current || current.field !== field) return { field, descending: false }
  return current.descending ? null : { field, descending: true }
}

/** The 1-based first and last row on this page, or 0 and 0 when the list is empty. */
export function rowRange(page: PageInfo): { from: number; to: number } {
  if (page.totalItems === 0) return { from: 0, to: 0 }
  const from = (page.pageNumber - 1) * page.pageSize + 1
  return { from, to: Math.min(page.totalItems, from + page.pageSize - 1) }
}

function positive(value: string | null, fallback: number): number {
  const n = Number(value)
  return Number.isInteger(n) && n >= 1 ? n : fallback
}

export interface Paging {
  page: number
  size: number
  /** The sort as the API takes it, or undefined for the list's own order. */
  order: string | undefined
  search: string
  /** The paging part of a list request. */
  query: { PageNumber: number; PageSize: number; Order?: string; Search?: string }
  setPage: (page: number) => void
  setSize: (size: number) => void
  toggleSort: (field: string) => void
  /** Sets the sort directly (a sort menu rather than a column heading); an empty string is the list's own order. */
  setOrder: (order: string) => void
  setSearch: (search: string) => void
  /** Back to page 1 after a filter the page owns changes. */
  firstPage: () => void
}

/**
 * Page, page size, sort and search for a list, kept in the URL (`?page=3&size=50&sort=weekStart,desc&q=lake`) so a reload, the back button
 * and a pasted link all land on the same rows. Changing the size, the sort or the search goes back to page 1.
 */
export function usePaging(scope = ''): Paging {
  const [params, setParams] = useSearchParams()
  // A page with several lists gives each its own `scope`, so `?units-page=2` and `?clinicians-page=3` do not collide.
  const key = (name: string) => (scope ? `${scope}-${name}` : name)
  const page = positive(params.get(key('page')), 1)
  const requested = positive(params.get(key('size')), DEFAULT_PAGE_SIZE)
  const size = (PAGE_SIZES as readonly number[]).includes(requested) ? requested : DEFAULT_PAGE_SIZE
  const order = params.get(key('sort')) ?? undefined
  const search = params.get(key('q')) ?? ''

  const update = useCallback(
    (patch: Record<string, string | null>, replace: boolean) =>
      setParams(
        (prev) => {
          const next = new URLSearchParams(prev)
          for (const [key, value] of Object.entries(patch)) {
            if (value === null || value === '') next.delete(key)
            else next.set(key, value)
          }
          return next
        },
        { replace },
      ),
    [setParams],
  )

  return {
    page,
    size,
    order,
    search,
    query: {
      PageNumber: page,
      PageSize: size,
      Order: order,
      Search: search.trim() || undefined,
    },
    setPage: (p) => update({ [key('page')]: p <= 1 ? null : String(p) }, false),
    setSize: (s) =>
      update(
        { [key('size')]: s === DEFAULT_PAGE_SIZE ? null : String(s), [key('page')]: null },
        true,
      ),
    toggleSort: (field) => {
      const next = nextSort(parseOrder(order), field)
      update({ [key('sort')]: next ? formatOrder(next) : null, [key('page')]: null }, true)
    },
    setOrder: (value) => update({ [key('sort')]: value || null, [key('page')]: null }, true),
    setSearch: (q) => update({ [key('q')]: q || null, [key('page')]: null }, true),
    firstPage: () => update({ [key('page')]: null }, true),
  }
}
