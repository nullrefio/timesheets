import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { StatusBadge } from './StatusBadge'

describe('StatusBadge', () => {
  it.each([
    ['Draft', 'neutral'],
    ['Submitted', 'info'],
    ['Approved', 'success'],
    ['Rejected', 'danger'],
    ['Pending', 'warning'],
    ['Void', 'danger'],
    ['Invited', 'info'],
    ['Locked', 'warning'],
    ['Deactivated', 'neutral'],
  ])('%s is %s', (status, tone) => {
    render(<StatusBadge status={status} />)
    const badge = screen.getByText(status, { exact: false })
    expect(badge.className).toContain(`badge-${tone}`)
    expect(badge.getAttribute('data-status')).toBe(status)
  })

  it('always shows the words, not only a colour', () => {
    render(<StatusBadge status="Invoiced" />)
    expect(screen.getByText(/Invoiced/)).toBeTruthy()
  })

  it('falls back to neutral for a status it does not know', () => {
    render(<StatusBadge status="SomethingNew" />)
    expect(screen.getByText(/Something new/).className).toContain('badge-neutral')
  })
})
