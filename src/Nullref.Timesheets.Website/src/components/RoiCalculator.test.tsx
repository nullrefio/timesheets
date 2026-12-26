import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { roi } from '../lib/roi'
import { RoiCalculator } from './RoiCalculator'

describe('roi', () => {
  it('works out hours and cash from the visitor’s own figures', () => {
    const r = roi({
      clinicians: 10,
      timesheetsPerClinicianPerWeek: 1,
      minutesPerTimesheetToday: 30,
      minutesPerTimesheetTarget: 6,
      daysToInvoiceToday: 14,
      daysToInvoiceTarget: 7,
      billedPerClinicianPerWeek: 2600,
    })
    expect(r.hoursSavedPerWeek).toBe(4)
    expect(r.hoursSavedPerYear).toBe(208)
    expect(r.cashBroughtForward).toBe(26000)
  })

  it('never saves less than nothing', () => {
    const r = roi({
      clinicians: 5,
      timesheetsPerClinicianPerWeek: 1,
      minutesPerTimesheetToday: 5,
      minutesPerTimesheetTarget: 10,
      daysToInvoiceToday: 3,
      daysToInvoiceTarget: 9,
      billedPerClinicianPerWeek: 1000,
    })
    expect(r.hoursSavedPerWeek).toBe(0)
    expect(r.cashBroughtForward).toBe(0)
  })
})

describe('RoiCalculator', () => {
  it('starts from example figures, shows their result, and states the formula', () => {
    render(<RoiCalculator />)
    for (const box of screen.getAllByRole('spinbutton')) expect(box).not.toHaveValue(null)
    expect(within(screen.getByLabelText('Your result')).getByText('$65,000.00')).toBeVisible()
    expect(screen.getByText(/Hours saved per week = clinicians/)).toBeVisible()
  })

  it('asks for every box once one is cleared', async () => {
    const user = userEvent.setup()
    render(<RoiCalculator />)
    await user.clear(screen.getAllByRole('spinbutton')[0])
    expect(screen.getByText('Fill in every box to see your result.')).toBeVisible()
  })

  it('shows the result once every figure is entered', async () => {
    const user = userEvent.setup()
    render(<RoiCalculator />)
    const values = ['10', '1', '30', '6', '14', '7', '2600']
    const boxes = screen.getAllByRole('spinbutton')
    for (const [i, v] of values.entries()) {
      await user.clear(boxes[i])
      await user.type(boxes[i], v)
    }
    const result = screen.getByLabelText('Your result')
    expect(within(result).getByText('4')).toBeVisible()
    expect(within(result).getByText('$26,000.00')).toBeVisible()
  })
})
