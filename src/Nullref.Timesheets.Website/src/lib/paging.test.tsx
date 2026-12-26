// @vitest-environment jsdom
import { describe, expect, it } from 'vitest'
import { act, renderHook } from '@testing-library/react'
import { MemoryRouter, useLocation } from 'react-router-dom'
import type { ReactNode } from 'react'
import { formatOrder, nextSort, parseOrder, rowRange, usePaging } from './paging'

describe('sort order', () => {
  it('reads and writes the API form', () => {
    expect(parseOrder('weekStart,desc')).toEqual({ field: 'weekStart', descending: true })
    expect(parseOrder('status')).toEqual({ field: 'status', descending: false })
    expect(parseOrder('')).toBeNull()
    expect(parseOrder(undefined)).toBeNull()
    expect(formatOrder({ field: 'total', descending: true })).toBe('total,desc')
    expect(formatOrder({ field: 'total', descending: false })).toBe('total')
  })

  it('cycles ascending, descending, then back to the list order', () => {
    const asc = nextSort(null, 'total')
    expect(asc).toEqual({ field: 'total', descending: false })
    const desc = nextSort(asc, 'total')
    expect(desc).toEqual({ field: 'total', descending: true })
    expect(nextSort(desc, 'total')).toBeNull()
    expect(nextSort(desc, 'status')).toEqual({ field: 'status', descending: false })
  })
})

describe('rowRange', () => {
  it('counts rows, not pages', () => {
    expect(rowRange({ pageNumber: 2, pageSize: 25, totalItems: 3214, totalPages: 129 })).toEqual({
      from: 26,
      to: 50,
    })
    expect(rowRange({ pageNumber: 129, pageSize: 25, totalItems: 3214, totalPages: 129 })).toEqual({
      from: 3201,
      to: 3214,
    })
    expect(rowRange({ pageNumber: 1, pageSize: 25, totalItems: 0, totalPages: 0 })).toEqual({
      from: 0,
      to: 0,
    })
  })
})

describe('usePaging', () => {
  const at = (url: string) =>
    function Wrapper({ children }: { children: ReactNode }) {
      return <MemoryRouter initialEntries={[url]}>{children}</MemoryRouter>
    }
  const hook = (url: string) =>
    renderHook(
      () => {
        const paging = usePaging()
        return { paging, search: useLocation().search }
      },
      { wrapper: at(url) },
    )

  it('reads page, size, sort and search from the address', () => {
    const { result } = hook('/x?page=3&size=50&sort=total,desc&q=lake')
    expect(result.current.paging.query).toEqual({
      PageNumber: 3,
      PageSize: 50,
      Order: 'total,desc',
      Search: 'lake',
    })
  })

  it('falls back to page 1 of 25 for a missing or unsupported value', () => {
    const { result } = hook('/x?page=abc&size=7')
    expect(result.current.paging.query).toEqual({
      PageNumber: 1,
      PageSize: 25,
      Order: undefined,
      Search: undefined,
    })
  })

  it('writes the page to the address and drops it again on page 1', () => {
    const { result } = hook('/x')
    act(() => result.current.paging.setPage(4))
    expect(result.current.search).toBe('?page=4')
    act(() => result.current.paging.setPage(1))
    expect(result.current.search).toBe('')
  })

  it('goes back to page 1 when the sort, size or search changes, and keeps other parameters', () => {
    const { result } = hook('/x?m=abc&page=5')
    act(() => result.current.paging.toggleSort('status'))
    expect(new URLSearchParams(result.current.search).get('sort')).toBe('status')
    expect(new URLSearchParams(result.current.search).get('page')).toBeNull()
    expect(new URLSearchParams(result.current.search).get('m')).toBe('abc')
    act(() => result.current.paging.toggleSort('status'))
    expect(new URLSearchParams(result.current.search).get('sort')).toBe('status,desc')
    act(() => result.current.paging.toggleSort('status'))
    expect(new URLSearchParams(result.current.search).get('sort')).toBeNull()
    act(() => result.current.paging.setPage(3))
    act(() => result.current.paging.setSize(100))
    expect(new URLSearchParams(result.current.search).get('size')).toBe('100')
    expect(new URLSearchParams(result.current.search).get('page')).toBeNull()
    act(() => result.current.paging.setSearch('x'))
    expect(new URLSearchParams(result.current.search).get('q')).toBe('x')
  })
})
