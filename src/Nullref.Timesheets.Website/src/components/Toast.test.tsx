import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ToastProvider } from './Toast'
import { useToast } from './toastContext'

function Buttons() {
  const toast = useToast()
  return (
    <>
      <button onClick={() => toast.show('Saved it.')}>ok</button>
      <button onClick={() => toast.show('Nope.', 'error')}>bad</button>
    </>
  )
}

afterEach(() => vi.useRealTimers())

describe('Toast', () => {
  it('announces success politely and errors as alerts', async () => {
    render(
      <ToastProvider>
        <Buttons />
      </ToastProvider>,
    )
    await userEvent.click(screen.getByText('ok'))
    await userEvent.click(screen.getByText('bad'))
    expect(screen.getByRole('status')).toHaveTextContent('Saved it.')
    expect(screen.getByRole('alert')).toHaveTextContent('Nope.')
  })

  it('can be dismissed and goes away on its own', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    render(
      <ToastProvider>
        <Buttons />
      </ToastProvider>,
    )
    await userEvent.click(screen.getByText('ok'))
    await userEvent.click(screen.getByRole('button', { name: 'Dismiss' }))
    expect(screen.queryByText('Saved it.')).toBeNull()

    await userEvent.click(screen.getByText('ok'))
    act(() => {
      vi.advanceTimersByTime(4100)
    })
    expect(screen.queryByText('Saved it.')).toBeNull()
  })

  it('throws a clear error without a provider', () => {
    const spy = vi.spyOn(console, 'error').mockImplementation(() => {})
    expect(() => render(<Buttons />)).toThrow(/ToastProvider/)
    spy.mockRestore()
  })
})
