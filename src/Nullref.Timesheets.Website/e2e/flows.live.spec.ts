import { expect, test } from '@playwright/test'
import type { Page } from '@playwright/test'

/**
 * Runs against the real API and a database seeded with the mock data (MockData.TestHarness / the seeded PostgreSQL).
 * Start the API (port 6280) first, then `npx playwright test --project=live`.
 *
 *   E2E_CLINICIAN_EMAIL   a clinician with an active assignment today and no submitted week yet
 *   E2E_APPROVER_EMAIL    that clinician's facility approver (approver1@example.test, ...)
 *   E2E_BILLING_EMAIL     default billing@example.test
 *   E2E_PASSWORD          default Demo-pass-2026 (the documented mock-data password)
 *   E2E_APPROVAL_LINK     optional: the /approve/<token> path from the API's Debug log, for the approve-by-link step
 *
 * The flows change data, so re-seed an empty database between runs.
 */
const password = process.env.E2E_PASSWORD ?? 'Demo-pass-2026'
const clinician = process.env.E2E_CLINICIAN_EMAIL
const approver = process.env.E2E_APPROVER_EMAIL
const billing = process.env.E2E_BILLING_EMAIL ?? 'billing@example.test'

async function signIn(page: Page, email: string) {
  await page.goto('/login')
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password').fill(password)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).not.toHaveURL(/\/login$/)
}

test.describe.configure({ mode: 'serial' })

test('clinician enters this week and submits it', async ({ page }) => {
  test.skip(!clinician, 'set E2E_CLINICIAN_EMAIL')
  await signIn(page, clinician!)
  await expect(page).toHaveURL(/\/week$/)

  const start = page.getByRole('button', { name: 'Start this week' })
  if (await start.count()) {
    await start.first().click()
    await page.getByRole('link', { name: 'Open the week' }).click()
  } else {
    await page
      .getByRole('link', { name: /Enter hours|View week/ })
      .first()
      .click()
  }

  const detail = page.getByRole('tab', { name: 'Detail' })
  test.skip(
    (await detail.count()) === 0,
    'this week is not an editable draft; re-seed the database',
  )
  await detail.click()
  await page.getByRole('button', { name: 'Add shift' }).click()
  await page.getByRole('button', { name: 'Save shift' }).click()
  await expect(page.getByRole('cell', { name: /^\d+\.\d\d$/ }).first()).toBeVisible()

  await page.getByRole('button', { name: 'Submit for approval' }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Submit' }).click()
  await expect(page.getByText('Submitted').first()).toBeVisible()
})

test('approver approves from the queue, or by link when one is supplied', async ({ page }) => {
  test.skip(!approver, 'set E2E_APPROVER_EMAIL')
  const link = process.env.E2E_APPROVAL_LINK
  if (link) {
    await page.goto(link)
    await page.getByRole('button', { name: 'Approve', exact: true }).click()
    await expect(page.getByRole('status')).toContainText('this link no longer works')
    return
  }
  await signIn(page, approver!)
  await expect(page).toHaveURL(/\/approvals$/)
  await page.getByRole('table').getByRole('link').first().click()
  await page.getByRole('button', { name: 'Approve timesheet' }).click()
  await expect(page.getByText('Approved').first()).toBeVisible()
})

test('billing builds a draft invoice and issues it', async ({ page }) => {
  await signIn(page, billing)
  await expect(page).toHaveURL(/\/invoices$/)
  await page.getByLabel('Facility').selectOption({ index: 1 })
  await page.getByRole('button', { name: 'Build draft' }).click()
  await expect(page.getByRole('heading', { name: 'Draft invoice' })).toBeVisible()
  await page.getByRole('button', { name: 'Issue', exact: true }).click()
  await page.getByRole('dialog').getByRole('button', { name: 'Issue invoice' }).click()
  await expect(page.getByRole('heading', { name: /^INV-\d{4}-\d{5}$/ })).toBeVisible()
})
