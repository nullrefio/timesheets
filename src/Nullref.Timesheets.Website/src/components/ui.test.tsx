import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { Toggle } from './ui'

describe('Toggle', () => {
  it('is a switch with its label, and reports the new state when pressed', async () => {
    const onChange = vi.fn()
    render(<Toggle checked={false} onChange={onChange} label="Unread only" />)

    const toggle = screen.getByRole('switch', { name: 'Unread only' })
    expect(toggle).not.toBeChecked()
    await userEvent.click(toggle)

    expect(onChange).toHaveBeenCalledWith(true)
  })

  it('can be named for screen readers when it has no visible label, and can be disabled', async () => {
    const onChange = vi.fn()
    render(<Toggle checked ariaLabel="Approved by email" disabled onChange={onChange} />)

    const toggle = screen.getByRole('switch', { name: 'Approved by email' })
    expect(toggle).toBeChecked()
    expect(toggle).toBeDisabled()
    await userEvent.click(toggle)
    expect(onChange).not.toHaveBeenCalled()
  })
})
