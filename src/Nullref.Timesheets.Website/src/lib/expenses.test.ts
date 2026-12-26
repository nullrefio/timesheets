import { describe, expect, it } from 'vitest'
import type { Expense } from './api'
import {
  expenseIdFromErrors,
  groupExpenses,
  mileageAmount,
  mileageBasis,
  rateText,
} from './expenses'

const expense = (over: Partial<Expense>): Expense =>
  ({
    expenseId: 'e1',
    timesheetId: 't',
    expenseType: 'Lodging',
    expenseDate: '2026-10-06',
    description: 'Hotel',
    amount: 118,
    isBillable: true,
    isVoid: false,
    correctionStatus: 'NotApplicable',
    isEffective: true,
    needsReceipt: false,
    receipts: [],
    ...over,
  }) as Expense

describe('mileageAmount', () => {
  it('multiplies miles by the rate', () => {
    expect(mileageAmount(142, 0.725)).toBe(102.95)
    expect(mileageAmount(100, 0.7)).toBe(70)
  })

  it('rounds half a cent away from zero, which floating point alone gets wrong', () => {
    // 0.2 mi x $0.725 = $0.145 exactly: half a cent, so up to 0.15 (0.2 * 0.725 is 0.14499999999999999 in floating point).
    expect(mileageAmount(0.2, 0.725)).toBe(0.15)
    expect(mileageAmount(10.1, 0.725)).toBe(7.32)
    expect(mileageAmount(0, 0.725)).toBe(0)
  })
})

describe('mileageBasis and rateText', () => {
  it('shows miles times the rate, and nothing for other expenses', () => {
    expect(mileageBasis({ miles: 142, ratePerMile: 0.725 })).toBe('142 mi × $0.725')
    expect(mileageBasis({ miles: 10.5, ratePerMile: 0.7 })).toBe('10.5 mi × $0.70')
    expect(mileageBasis({ miles: null, ratePerMile: null })).toBeNull()
  })

  it('keeps at least two decimals', () => {
    expect(rateText(0.67)).toBe('$0.67')
    expect(rateText(0.72499)).toBe('$0.725')
  })
})

describe('groupExpenses', () => {
  it('lists what counts now, with a waiting correction under it, and keeps the rest as history', () => {
    const original = expense({ expenseId: 'a', isEffective: false })
    const approved = expense({
      expenseId: 'b',
      adjustsExpenseId: 'a',
      correctionStatus: 'Approved',
      amount: 100,
    })
    const waiting = expense({
      expenseId: 'c',
      adjustsExpenseId: 'b',
      correctionStatus: 'Pending',
      isEffective: false,
      amount: 90,
    })
    const rejected = expense({
      expenseId: 'd',
      adjustsExpenseId: 'a',
      correctionStatus: 'Rejected',
      isEffective: false,
    })

    const { groups, history, orphanPending } = groupExpenses([
      original,
      approved,
      waiting,
      rejected,
    ])

    expect(groups).toHaveLength(1)
    expect(groups[0].current.expenseId).toBe('b')
    expect(groups[0].pending?.expenseId).toBe('c')
    expect(history.map((e) => e.expenseId)).toEqual(['a', 'd'])
    expect(orphanPending).toEqual([])
  })
})

describe('expenseIdFromErrors', () => {
  it('finds the row a submit error names', () => {
    expect(expenseIdFromErrors({ 'Expenses.abc-123': ['Add a receipt'] })).toBe('abc-123')
    expect(expenseIdFromErrors({ timesheetId: ['x'] })).toBeNull()
    expect(expenseIdFromErrors(undefined)).toBeNull()
  })
})
