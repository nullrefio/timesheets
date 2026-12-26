import type { Expense, RequestExpenseCorrection, SaveExpense } from './api'

/**
 * Mileage in cents the way the server rounds it (D8: half away from zero at line level), worked in integers so a product that lands on
 * exactly half a cent is not nudged the wrong way by floating point. Miles have one decimal, a rate up to five.
 */
export function mileageAmount(miles: number, ratePerMile: number): number {
  const tenthsOfMiles = Math.round(miles * 10)
  const hundredThousandthsOfDollar = Math.round(ratePerMile * 100_000)
  const millionthsOfDollar = tenthsOfMiles * hundredThousandthsOfDollar
  return Math.floor((millionthsOfDollar + 5_000) / 10_000) / 100
}

/** `0.725`, `0.70`: a per-mile rate with at least two and at most four decimals. */
export function rateText(ratePerMile: number): string {
  return `$${ratePerMile.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 4 })}`
}

/** `142 mi × $0.725` for a mileage expense; null for anything else. */
export function mileageBasis(e: Pick<Expense, 'miles' | 'ratePerMile'>): string | null {
  if (e.miles == null || e.ratePerMile == null) return null
  return `${e.miles.toLocaleString('en-US', { maximumFractionDigits: 1 })} mi × ${rateText(e.ratePerMile)}`
}

export interface ExpenseGroup {
  /** What counts now. */
  current: Expense
  /** A correction (or removal) of it that is waiting for a decision. */
  pending?: Expense
}

/**
 * The listing, as the clinician and approver think of it: each expense that counts now, with any correction waiting on it, and
 * everything else (replaced originals, rejected or withdrawn corrections) kept apart as history.
 */
export function groupExpenses(all: readonly Expense[]): {
  groups: ExpenseGroup[]
  history: Expense[]
  orphanPending: Expense[]
} {
  const current = all.filter((e) => e.isEffective)
  const pendingBy = new Map<string, Expense>()
  for (const e of all)
    if (e.correctionStatus === 'Pending' && e.adjustsExpenseId) pendingBy.set(e.adjustsExpenseId, e)

  const groups = current.map((e) => ({ current: e, pending: pendingBy.get(e.expenseId) }))
  const shown = new Set<string>([
    ...current.map((e) => e.expenseId),
    ...[...pendingBy.values()].map((e) => e.expenseId),
  ])
  const history = all.filter((e) => !shown.has(e.expenseId))
  const currentIds = new Set(current.map((e) => e.expenseId))
  const orphanPending = [...pendingBy.entries()]
    .filter(([target]) => !currentIds.has(target))
    .map(([, e]) => e)
  return { groups, history, orphanPending }
}

/** The expense a submit error is about: the server names the row as `Expenses.<id>`. */
export function expenseIdFromErrors(errors: Record<string, string[]> | undefined): string | null {
  const key = Object.keys(errors ?? {}).find((k) => k.startsWith('Expenses.'))
  return key ? key.slice('Expenses.'.length) : null
}

/** The element id a row carries, so a message can point to it. */
export const expenseRowId = (expenseId: string) => `expense-${expenseId}`

/** The wire body of a correction request from a form's value. */
export function toCorrectionBody(
  value: SaveExpense & { reason?: string },
): RequestExpenseCorrection {
  const { reason, ...rest } = value
  return { ...rest, reason: reason ?? '' }
}
