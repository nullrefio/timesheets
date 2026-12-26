// @vitest-environment jsdom
import { describe, expect, it, vi } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Pager } from './Pager'
import { SortHeader } from './SortHeader'

const page = (over: Partial<Parameters<typeof Pager>[0]['page']> = {}) => ({
  pageNumber: 2,
  pageSize: 25,
  totalItems: 3214,
  totalPages: 129,
  ...over,
})

describe('Pager', () => {
  it('says which rows are showing and moves between pages', async () => {
    const onPage = vi.fn()
    render(<Pager page={page()} onPage={onPage} onSize={vi.fn()} />)

    expect(screen.getByRole('status')).toHaveTextContent('Showing 26-50 of 3,214')
    await userEvent.click(screen.getByRole('button', { name: 'First' }))
    await userEvent.click(screen.getByRole('button', { name: 'Previous' }))
    await userEvent.click(screen.getByRole('button', { name: 'Next' }))
    await userEvent.click(screen.getByRole('button', { name: 'Last' }))
    expect(onPage.mock.calls.map((c) => c[0])).toEqual([1, 1, 3, 129])
  })

  it('disables first and previous on page 1, next and last on the last page', () => {
    const { rerender } = render(
      <Pager page={page({ pageNumber: 1 })} onPage={vi.fn()} onSize={vi.fn()} />,
    )
    expect(screen.getByRole('button', { name: 'First' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Previous' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Next' })).toBeEnabled()
    rerender(<Pager page={page({ pageNumber: 129 })} onPage={vi.fn()} onSize={vi.fn()} />)
    expect(screen.getByRole('button', { name: 'Next' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Last' })).toBeDisabled()
    expect(screen.getByRole('status')).toHaveTextContent('Showing 3,201-3,214 of 3,214')
  })

  it('offers 25, 50 and 100 rows a page', async () => {
    const onSize = vi.fn()
    render(<Pager page={page()} onPage={vi.fn()} onSize={onSize} />)
    const select = screen.getByLabelText('Rows per page')
    expect(Array.from((select as HTMLSelectElement).options).map((o) => o.value)).toEqual([
      '25',
      '50',
      '100',
    ])
    await userEvent.selectOptions(select, '100')
    expect(onSize).toHaveBeenCalledWith(100)
  })

  it('is not shown when everything fits on one page', () => {
    render(
      <Pager
        page={page({ totalItems: 12, totalPages: 1, pageNumber: 1 })}
        onPage={vi.fn()}
        onSize={vi.fn()}
      />,
    )
    expect(screen.queryByRole('navigation')).toBeNull()
  })
})

describe('SortHeader', () => {
  const table = (order: string | null, sortable: string[] | undefined, onSort = vi.fn()) =>
    render(
      <table>
        <thead>
          <tr>
            <SortHeader field="total" order={order} sortable={sortable} onSort={onSort}>
              Total
            </SortHeader>
          </tr>
        </thead>
      </table>,
    )

  it('sorts when pressed and says which way the column is sorted', async () => {
    const onSort = vi.fn()
    table('total,desc', ['total'], onSort)
    expect(screen.getByRole('columnheader')).toHaveAttribute('aria-sort', 'descending')
    await userEvent.click(screen.getByRole('button', { name: /Total/ }))
    expect(onSort).toHaveBeenCalledWith('total')
  })

  it('reports an unsorted and an ascending column', () => {
    const { unmount } = table(null, ['total'])
    expect(screen.getByRole('columnheader')).toHaveAttribute('aria-sort', 'none')
    unmount()
    table('total', ['total'])
    expect(screen.getByRole('columnheader')).toHaveAttribute('aria-sort', 'ascending')
  })

  it('stays plain text for a field the API cannot sort', () => {
    table(null, ['status'])
    expect(screen.queryByRole('button')).toBeNull()
    expect(screen.getByRole('columnheader')).toHaveTextContent('Total')
  })
})
