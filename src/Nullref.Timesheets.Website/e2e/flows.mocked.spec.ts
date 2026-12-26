import { expect, test } from '@playwright/test'
import type { Page } from '@playwright/test'
import { SHEET_ID, TOKEN, inboxMessage, installFakeApi } from './fakeApi'

async function signIn(page: Page, password = 'right') {
  await page.goto('/login')
  await page.getByLabel('Email').fill('someone@example.test')
  await page.getByLabel('Password').fill(password)
  await page.getByRole('button', { name: 'Sign in' }).click()
}

test('a wrong password shows the server message and stays on sign-in', async ({ page }) => {
  await installFakeApi(page, 'Clinician')
  await signIn(page, 'wrong')
  await expect(page.getByRole('alert')).toContainText('Email or password is wrong.')
  await expect(page).toHaveURL(/\/login$/)
})

test('clinician starts the week, types a shift in the grid and submits it', async ({ page }) => {
  const { state } = await installFakeApi(page, 'Clinician')
  await signIn(page)

  await expect(page).toHaveURL(/\/week$/)
  await expect(page.getByRole('heading', { name: 'My week' })).toBeVisible()
  await page.getByRole('button', { name: 'Start this week' }).click()
  await page.getByRole('link', { name: 'Open the week' }).click()

  await expect(page).toHaveURL(new RegExp(`/timesheets/${SHEET_ID}$`))
  await expect(page.getByRole('tab', { name: 'Week grid' })).toHaveAttribute(
    'aria-selected',
    'true',
  )

  // Type the first day's times and press Enter: that one row is saved.
  await page
    .getByRole('textbox', { name: / start$/ })
    .first()
    .fill('7a')
  await page.getByRole('textbox', { name: / end$/ }).first().fill('7p')
  await page.getByRole('textbox', { name: / end$/ }).first().press('Enter')
  await expect(page.getByText('Saved 1 change.')).toBeVisible()
  await expect(page.getByRole('row', { name: /Week total/ })).toContainText('11.50') // 7a-7p less a 30 minute break

  await page.getByRole('button', { name: 'Submit for approval' }).click()
  const dialog = page.getByRole('dialog')
  await expect(dialog).toContainText('cannot edit the week afterwards')
  await expect(dialog.getByRole('button', { name: 'Submit' })).toBeDisabled() // nothing is signed yet
  await dialog
    .getByRole('switch', { name: /I certify these hours and expenses are accurate/ })
    .check({ force: true })
  await dialog.getByLabel('Your full name').fill('Casey Nurse')
  await dialog.getByRole('button', { name: 'Submit' }).click()

  await expect(page.getByText('Submitted').first()).toBeVisible()
  await expect(page.getByRole('tab', { name: 'Week grid' })).toHaveCount(0)
  expect(state.status).toBe('Submitted')
  expect(state.entries).toHaveLength(1)
})

test('the Detail tab still adds a single shift', async ({ page }) => {
  await installFakeApi(page, 'Clinician')
  await signIn(page)
  await page.getByRole('button', { name: 'Start this week' }).click()
  await page.getByRole('link', { name: 'Open the week' }).click()

  await page.getByRole('tab', { name: 'Detail' }).click()
  await expect(page.getByText('No shifts yet.')).toBeVisible()
  await page.getByRole('button', { name: 'Add shift' }).click()
  await page.getByRole('button', { name: 'Save shift' }).click()
  await expect(page.getByRole('cell', { name: '11.50' })).toBeVisible()
})

test('approver approves from the queue', async ({ page }) => {
  const { state } = await installFakeApi(page, 'Approver')
  state.status = 'Submitted'
  state.opened = true
  state.entries.push({
    shiftEntryId: 'e-1',
    timesheetId: SHEET_ID,
    start: '2026-10-05T07:00:00',
    end: '2026-10-05T19:00:00',
    unpaidBreakMinutes: 30,
    paidMinutes: 690,
    shiftType: 'Regular',
    unit: null,
    note: null,
    adjustsEntryId: null,
    isVoid: false,
    correctionStatus: 'NotApplicable',
    adjustmentReason: null,
  })
  await signIn(page)

  await expect(page).toHaveURL(/\/approvals$/)
  await page.getByRole('link').filter({ hasText: '-' }).first().click()
  await page.getByRole('button', { name: 'Approve timesheet' }).click()
  await expect(page.getByText('Approved').first()).toBeVisible()
  expect(state.status).toBe('Approved')
})

test('approve by emailed link works once, then the link is uniformly invalid', async ({ page }) => {
  const { state } = await installFakeApi(page, 'Approver')
  state.status = 'Submitted'
  state.opened = true

  await page.goto(`/approve/${TOKEN}`)
  await expect(page.getByRole('heading', { name: 'Approve timesheet' })).toBeVisible()
  await page.getByRole('button', { name: 'Approve', exact: true }).click()
  await expect(page.getByRole('status')).toContainText('this link no longer works')

  await page.reload()
  await expect(
    page.getByRole('heading', { name: 'This link is not valid or has already been used' }),
  ).toBeVisible()

  await page.goto('/approve/made-up-token')
  await expect(
    page.getByRole('heading', { name: 'This link is not valid or has already been used' }),
  ).toBeVisible()
})

test('billing builds a draft invoice and issues it after confirming', async ({ page }) => {
  const { state } = await installFakeApi(page, 'Billing')
  state.status = 'Approved'
  state.opened = true
  await signIn(page)

  await expect(page).toHaveURL(/\/invoices$/)
  await page.getByLabel('Facility').selectOption({ label: 'Lakeside Medical' })
  await page.getByRole('button', { name: 'Build draft' }).click()

  await expect(page.getByRole('heading', { name: 'Draft invoice' })).toBeVisible()
  await expect(page.getByText('$650.00').first()).toBeVisible()
  await page.getByRole('button', { name: 'Issue', exact: true }).click()
  await expect(page.getByRole('dialog')).toContainText('never reused')
  await page.getByRole('dialog').getByRole('button', { name: 'Issue invoice' }).click()

  await expect(page.getByRole('heading', { name: 'INV-2026-00001' })).toBeVisible()
  expect(state.invoice?.status).toBe('Issued')
})

test('a role without the permission gets an explanation, not a blank page', async ({ page }) => {
  await installFakeApi(page, 'Clinician')
  await signIn(page)
  await page.goto('/payroll')
  await expect(page.getByText('Not available for your role')).toBeVisible()
})

test('dark theme toggles design tokens', async ({ page }) => {
  await installFakeApi(page, 'Clinician')
  await page.goto('/login')
  await page.getByRole('button', { name: 'Dark mode' }).click()
  await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark')
})

test('every page states that this is a proof of concept', async ({ page }) => {
  await installFakeApi(page, 'Clinician')
  await page.goto('/login')
  await expect(page.getByRole('contentinfo')).toContainText('Proof of concept')
})

test('signed-out visitors see the overview, the explanations and the footer links', async ({
  page,
}) => {
  await installFakeApi(page, 'Clinician')
  await page.goto('/')
  await expect(page).toHaveURL(/\/$/)
  await expect(page.getByRole('heading', { level: 1 })).toContainText('Every hour counted once')
  await page.getByRole('contentinfo').getByRole('link', { name: 'How it works' }).click()
  await expect(page.getByRole('heading', { name: 'How it works', level: 1 })).toBeVisible()
  await page.getByRole('contentinfo').getByRole('link', { name: 'Why you need it' }).click()
  await expect(page.getByRole('heading', { name: 'Why you need it', level: 1 })).toBeVisible()
  await expect(
    page.getByRole('contentinfo').getByRole('link', { name: 'Nullref.io' }),
  ).toHaveAttribute('href', 'https://nullref.io')
})

test('an admin lands on the overview: key figures, charts with data tables, attention list and period switch', async ({
  page,
}) => {
  const { state } = await installFakeApi(page, 'Admin')
  await signIn(page)

  await expect(page.getByRole('heading', { name: 'Overview', level: 1 })).toBeVisible()
  await expect(page.getByRole('img', { name: /^Hours by week/ })).toBeVisible()
  await expect(
    page.getByRole('img', { name: /Timesheets by status: Draft 3, Submitted 4/ }),
  ).toBeVisible()
  await expect(page.getByRole('table', { name: 'Hours by week' })).toBeAttached()
  await expect(page.getByRole('img', { name: /Lakeside Medical: billed per week/ })).toBeVisible()
  await expect(
    page.getByRole('link', { name: /Draft invoice for Lakeside Medical, \$650/ }),
  ).toBeVisible()
  await expect(page.getByLabel('Key figures')).toContainText('Open receivables')
  await expect(page.getByRole('img', { name: /^Cash collected and expected/ })).toBeVisible()
  await expect(page.getByText('$4,800 waiting on 2 approvers')).toBeVisible()
  await expect(page.getByRole('link', { name: 'Lakeside Medical' }).first()).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Assignment runway' })).toBeVisible()

  await page.getByRole('button', { name: '4 weeks' }).click()
  await expect(page.getByRole('table', { name: 'Hours by week' }).getByRole('row')).toHaveCount(5) // header + 4
  expect(state.summaryRequests?.at(-1)).toBe('?weeks=4')
})

test('the timesheets board groups cards into five columns, filters, and switches to the table', async ({
  page,
}) => {
  await installFakeApi(page, 'Admin')
  await signIn(page)
  await page.goto('/timesheets')

  const board = page.getByRole('group', { name: 'Timesheets by status' })
  const totals = page.getByRole('status').filter({ hasText: 'timesheet' })
  for (const name of ['Draft', 'Submitted', 'Rejected', 'Approved', 'Invoiced'])
    await expect(board.getByRole('heading', { name, exact: true })).toBeVisible()
  const submitted = board.getByRole('region', { name: 'Submitted' })
  await expect(submitted.getByRole('link', { name: /Priya Nair/ })).toContainText('Waiting 9 days')
  await expect(board.getByRole('region', { name: 'Approved' }).getByRole('link')).toContainText(
    'OT 3h',
  )
  await expect(board.getByRole('region', { name: 'Rejected' }).getByRole('link')).toContainText(
    'Resubmitted',
  )
  await expect(totals).toContainText('6 timesheets')

  await page.getByLabel('Facility').selectOption({ label: 'Harbor Clinic' })
  await expect(totals).toContainText('3 timesheets')
  await page.getByLabel('Facility').selectOption({ label: 'All' })
  await page.getByLabel('Worker type').selectOption('Contractor1099')
  await expect(totals).toContainText('1 timesheet ')
  await page.getByLabel('Worker type').selectOption({ label: 'All' })

  await page.getByRole('button', { name: 'Table' }).click()
  await expect(page.getByRole('table')).toBeVisible()
  await expect(page.getByRole('row')).toHaveCount(7) // header + 6
  await page.reload()
  await expect(page.getByRole('button', { name: 'Table' })).toHaveAttribute('aria-pressed', 'true')
})

test("the board loads more cards a column at a time, and the totals stay the server's", async ({
  page,
}) => {
  await installFakeApi(page, 'Admin', { extraApproved: 30 }) // 31 approved: one page of 25 and 6 more
  await signIn(page)
  await page.goto('/timesheets')

  const approved = page.getByRole('region', { name: 'Approved' })
  const totals = page.getByRole('status').filter({ hasText: 'timesheet' })
  await expect(totals).toContainText('36 timesheets') // every card on the board, loaded or not
  await expect(approved.getByRole('link')).toHaveCount(25)
  await approved.getByRole('button', { name: /Load more \(6 left\)/ }).click()
  await expect(approved.getByRole('link')).toHaveCount(31)
  await expect(approved.getByRole('button', { name: /Load more/ })).toHaveCount(0)
  await expect(totals).toContainText('36 timesheets')
})

test('the table view pages and sorts on the server, and keeps both in the address', async ({
  page,
}) => {
  await installFakeApi(page, 'Admin', { extraApproved: 30 })
  await signIn(page)
  await page.goto('/timesheets')
  await page.getByRole('button', { name: 'Table' }).click()

  await expect(page.getByText('Showing 1-25 of 36')).toBeVisible()
  await page.getByRole('button', { name: 'Next' }).click()
  await expect(page.getByText('Showing 26-36 of 36')).toBeVisible()
  await expect(page).toHaveURL(/page=2/)
  await page.getByRole('button', { name: /Clinician/ }).click()
  await expect(page).toHaveURL(/sort=clinicianName/)
  await expect(page).not.toHaveURL(/page=2/) // sorting goes back to the first page
  await page.reload()
  await expect(page.getByRole('columnheader', { name: /Clinician/ })).toHaveAttribute(
    'aria-sort',
    'ascending',
  )
})

test('board: the card menu approves, rejects with a reason and reminds', async ({ page }) => {
  const { state } = await installFakeApi(page, 'Admin')
  await signIn(page)
  await page.goto('/timesheets')
  const col = (name: string) => page.getByRole('region', { name, exact: true })

  await page.getByRole('button', { name: 'Actions for Priya Nair' }).click()
  await expect(page.getByRole('menuitem')).toHaveText(['Approve', 'Reject…', 'Remind approver'])
  await page.getByRole('menuitem', { name: 'Remind approver' }).click()
  await expect(page.getByRole('status').filter({ hasText: 'Reminder sent' })).toContainText(
    'Lakeside Medical',
  )
  expect(state.boardCalls).toEqual(['b-2 remind'])
  await expect(col('Submitted').getByRole('link', { name: /Priya Nair/ })).toBeVisible()

  await page.getByRole('button', { name: 'Actions for Priya Nair' }).click()
  await page.keyboard.press('Escape')
  await expect(page.getByRole('menu')).toHaveCount(0)

  await page.getByRole('button', { name: 'Actions for Priya Nair' }).click()
  await page.getByRole('menuitem', { name: 'Approve', exact: true }).click()
  await expect(col('Approved').getByRole('link', { name: /Priya Nair/ })).toBeVisible()
  await expect(page.getByRole('status').filter({ hasText: 'Approved Priya' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Actions for Priya Nair' })).toHaveCount(0)

  await page.getByRole('button', { name: 'Actions for Tom Reyes' }).click()
  await page.getByRole('menuitem', { name: 'Reject…' }).click()
  await page.getByLabel('Reason').fill('no')
  await page.getByRole('button', { name: 'Reject', exact: true }).click()
  expect(state.boardCalls).toEqual(['b-2 remind', 'b-2 approve']) // too short: nothing sent
  await page.getByLabel('Reason').fill('Missing the Thursday shift')
  await page.getByRole('button', { name: 'Reject', exact: true }).click()
  // The server refuses (no rate in force): the card goes back and the message says why.
  await expect(page.getByRole('alert')).toContainText('No rate is in force for that week.')
  await expect(col('Submitted').getByRole('link', { name: /Tom Reyes/ })).toBeVisible()
})

test.describe('board drag and drop', () => {
  // A mouse on a desktop-sized window: the five columns are all on screen.
  test.use({ viewport: { width: 1600, height: 900 }, isMobile: false, hasTouch: false })

  test('board: dragging a waiting card onto a decision column decides it; other moves are not offered', async ({
    page,
  }) => {
    const { state } = await installFakeApi(page, 'Admin')
    await signIn(page)
    await page.goto('/timesheets')
    const col = (name: string) => page.getByRole('region', { name, exact: true })
    const drag = async (from: string, to: string) => {
      const a = (await page.getByRole('link', { name: new RegExp(from) }).boundingBox())!
      const b = (await col(to).boundingBox())!
      await page.mouse.move(a.x + a.width / 2, a.y + a.height / 2)
      await page.mouse.down()
      await page.mouse.move(a.x + a.width / 2 + 20, a.y + a.height / 2 + 20, { steps: 4 })
      await page.mouse.move(b.x + b.width / 2, b.y + 200, { steps: 8 })
      await page.mouse.up()
    }

    // Not a waiting card: nothing happens.
    await drag('Luis Ortega', 'Rejected')
    await expect(col('Approved').getByRole('link', { name: /Luis Ortega/ })).toBeVisible()
    expect(state.boardCalls).toEqual([])

    await drag('Priya Nair', 'Approved')
    await expect(col('Approved').getByRole('link', { name: /Priya Nair/ })).toBeVisible()
    expect(state.boardCalls).toEqual(['b-2 approve'])

    await drag('Tom Reyes', 'Rejected')
    await page.getByLabel('Reason').fill('Hours do not match the log')
    await page.getByRole('button', { name: 'Reject', exact: true }).click()
    await expect(page.getByRole('alert')).toContainText('No rate is in force')
    await expect(col('Submitted').getByRole('link', { name: /Tom Reyes/ })).toBeVisible()

    // A plain click still opens the card.
    await page.getByRole('link', { name: /Tom Reyes/ }).click()
    await expect(page).toHaveURL(/\/timesheets\/b-6$/)
  })
})

test.describe('invoices on a desktop window', () => {
  // The table scrolls sideways on a phone; a wide window shows every column and action.
  test.use({ viewport: { width: 1440, height: 900 }, isMobile: false, hasTouch: false })

  test('audit: the trail lists who changed what, with before and after, and filters on the server', async ({
    page,
  }) => {
    const { state } = await installFakeApi(page, 'Admin')
    await signIn(page)
    await page.goto('/audit')

    const list = page.getByRole('list', { name: 'Audit trail' })
    await expect(list.getByRole('listitem')).toHaveCount(2)
    await expect(list).toContainText('Alex Admin (Admin) from 203.0.113.7')
    const changes = page.getByRole('table', { name: 'Changes: Rate card changed' })
    await expect(changes).toContainText('70.00')
    await expect(changes).toContainText('72.50')

    await page.getByLabel('Record').selectOption('Invoice')
    await expect.poll(() => state.auditCalls.at(-1)).toContain('EntityKind=Invoice')
  })

  test('invoices: figures, status tabs, row actions and the PDF', async ({ page }) => {
    const { state } = await installFakeApi(page, 'Admin')
    await signIn(page)
    await page.goto('/invoices')

    const kpis = page
      .getByRole('list', { name: 'Invoice figures' })
      .or(page.getByLabel('Invoice figures'))
    await expect(kpis).toContainText('Outstanding')
    await expect(kpis).toContainText('$5,700') // 1,000 + 4,200 + 500
    await expect(kpis).toContainText('Overdue')
    await expect(page.getByRole('img', { name: /Billed and pay by week/ })).toBeVisible()
    await expect(page.getByRole('img', { name: /Open invoices by due date/ })).toBeVisible()

    const tabs = page.getByRole('group', { name: 'Invoice status' })
    await expect(tabs.getByRole('button', { name: 'All' })).toHaveAttribute('aria-pressed', 'true')
    await expect(page.getByText('10 days late')).toBeVisible()
    await tabs.getByRole('button', { name: 'Open' }).click()
    await expect(page.locator('.table-wrap').getByRole('row')).toHaveCount(3) // header + 2 issued
    await tabs.getByRole('button', { name: 'Void' }).click()
    await expect(page.locator('.table-wrap').getByRole('row')).toHaveCount(2)
    await tabs.getByRole('button', { name: 'Draft' }).click()

    // Issue a draft from its row, after confirming.
    await page.getByRole('button', { name: 'Issue', exact: true }).click()
    await expect(page.getByRole('dialog')).toContainText('Harbor Clinic')
    await page.getByRole('dialog').getByRole('button', { name: 'Issue invoice' }).click()
    await expect(
      page.getByRole('status').filter({ hasText: 'Issued INV-2026-00009' }),
    ).toBeVisible()
    expect(state.moneyCalls).toEqual(['inv-5 issue'])

    // Mark an open invoice paid.
    await tabs.getByRole('button', { name: 'Open' }).click()
    await page
      .getByRole('row', { name: /INV-2026-00007/ })
      .getByRole('button', { name: 'Mark paid' })
      .click()
    await page.getByRole('dialog').getByRole('button', { name: 'Mark paid' }).click()
    await expect(
      page.getByRole('status').filter({ hasText: 'INV-2026-00007 as paid' }),
    ).toBeVisible()
    expect(state.moneyCalls).toEqual(['inv-5 issue', 'inv-2 paid'])

    // The PDF downloads as a file.
    await tabs.getByRole('button', { name: 'Paid' }).click()
    const download = page.waitForEvent('download')
    await page.getByRole('button', { name: 'Download PDF for INV-2026-00006' }).click()
    expect((await download).suggestedFilename()).toBe('INV-2026-00006.pdf')
  })
})

test('payroll: batch cards show the totals and the W-2 / 1099 split, and the export downloads', async ({
  page,
}) => {
  const { state } = await installFakeApi(page, 'Admin')
  await signIn(page)
  await page.goto('/payroll')

  const cards = page.getByRole('article')
  await expect(cards).toHaveCount(2)
  const exported = cards.filter({ hasText: 'Exported' })
  await expect(exported).toContainText('$10,100.00')
  await expect(exported).toContainText('255') // hours
  await expect(exported).toContainText('12') // lines
  await expect(exported.getByRole('img', { name: /Pay split/ })).toHaveAccessibleName(
    /W-2 \$8,000\.00.*1099 \$2,100\.00/,
  )
  await expect(cards.filter({ hasText: 'Draft' })).toContainText('No pay date set')
  await expect(cards.filter({ hasText: 'Draft' }).getByRole('button')).toHaveCount(0)

  const download = page.waitForEvent('download')
  await exported.getByRole('button', { name: /Download CSV/ }).click()
  expect((await download).suggestedFilename()).toBe('payroll-20261005.csv')
  expect(state.moneyCalls).toEqual(['pb-1 csv'])
})

test('the bell shows an unread message, the inbox opens it and the count clears', async ({
  page,
}) => {
  const { state } = await installFakeApi(page, 'Clinician')
  await signIn(page)
  await expect(page.getByRole('link', { name: 'Messages, 1 unread' }).first()).toBeVisible()

  await page.goto('/messages')
  await page.getByRole('button', { name: /Your timesheet was approved/ }).click()
  await expect(
    page.frameLocator('iframe[title="Message body"]').getByText('Your week is approved.'),
  ).toBeVisible()
  await expect.poll(() => state.inboxRead).toBe(true)
})

test('clinician uploads the facility timesheet, reviews the suggested hours beside it and saves', async ({
  page,
}) => {
  const { state } = await installFakeApi(page, 'Clinician')
  await signIn(page)
  await page.getByRole('button', { name: 'Start this week' }).click()
  await page.getByRole('link', { name: 'Open the week' }).click()

  await page
    .getByLabel('Upload facility timesheet')
    .setInputFiles({ name: 'week.png', mimeType: 'image/png', buffer: Buffer.from('x') })

  // The scan opens beside the grid; nothing is a shift yet.
  await expect(page.getByRole('img', { name: /Scan of the facility timesheet/ })).toBeVisible()
  await page.getByRole('button', { name: 'Fill the week from this scan' }).click()
  await expect(page.getByText('From scan, not saved')).toBeVisible()
  expect(state.entries).toHaveLength(0)

  await page.getByRole('button', { name: 'Save week' }).click()
  await expect(page.getByText('Saved 1 change.')).toBeVisible()
  await expect(page.getByText('From scan, not saved')).toHaveCount(0)
  expect(state.entries).toHaveLength(1)
})

test('clinician clocks in, takes a break and clocks out, and the shift is saved', async ({
  page,
}) => {
  const { state } = await installFakeApi(page, 'Clinician')
  await signIn(page)

  await expect(page.getByRole('heading', { name: 'Time clock' })).toBeVisible()
  await page.getByRole('button', { name: 'Clock in' }).click()
  await expect(page.getByText('Clocked in at')).toBeVisible()
  await expect(page.getByRole('timer', { name: 'Time clocked in' })).toBeVisible()

  await page.getByRole('button', { name: 'Start break' }).click()
  await expect(page.getByText('On a break.')).toBeVisible()
  await page.getByRole('button', { name: 'End break' }).click()
  await page.getByRole('button', { name: 'Clock out' }).click()

  await expect(page.getByText('Shift saved: 7:00 AM to 3:30 PM, 8h paid.')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Clock in' })).toBeVisible()
  expect(state.clock.punches).toEqual(['ClockIn', 'BreakStart', 'BreakEnd', 'ClockOut'])
})

test('the home page shows the approval email and text in the hero, and the message story', async ({
  page,
}) => {
  await installFakeApi(page, 'Clinician')
  await page.goto('/')
  const hero = page.locator('.lp-hero')
  await expect(
    hero.getByLabel('Email: Timesheet ready: Jordan Lee, Oct 19-25 · 36.0 h'),
  ).toBeVisible()
  await expect(hero.getByLabel('Text message')).toContainText('Approve: https://ts.example/a/')
  const story = page.getByRole('list').filter({ hasText: 'Invoice INV-2026-0142' })
  await expect(story.getByLabel('Email: Invoice INV-2026-0142 from Your Agency Name')).toBeVisible()
  await expect(story.getByText('Pay invoice')).toBeVisible()
})

test('the ROI calculator works from the visitor’s own figures and shows its formula', async ({
  page,
}) => {
  await installFakeApi(page, 'Clinician')
  await page.goto('/')
  await expect(page.getByLabel('Your result')).toContainText('$65,000.00')
  const values = ['10', '1', '30', '6', '14', '7', '2600']
  const boxes = page.getByRole('spinbutton')
  for (const [i, v] of values.entries()) await boxes.nth(i).fill(v)
  const result = page.getByLabel('Your result')
  await expect(result).toContainText('4')
  await expect(result).toContainText('$26,000.00')
  await expect(page.getByText(/Hours saved per week = clinicians/)).toBeVisible()
})

test('See the inbox signs in as the demo approver and opens the newest approval email', async ({
  page,
}) => {
  await installFakeApi(page, 'Approver')
  await page.route('**/api/v1/message?*', (route) =>
    route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        items: [
          {
            ...inboxMessage(),
            messageId: 'm-1',
            kind: 'ApprovalRequested',
            subject: 'Timesheet ready: Jordan Lee',
          },
        ],
        totalItems: 1,
        pageNumber: 1,
        pageSize: 25,
        totalPages: 1,
        sortableFields: [],
        noCount: false,
        noCountLookAhead: 0,
        isLastPage: true,
      }),
    }),
  )
  await page.goto('/')
  await page.getByRole('link', { name: 'See the inbox' }).click()
  await expect(page).toHaveURL(/\/messages\?open=approval$/)
  await expect(page.getByRole('link', { name: /Messages/ }).first()).toBeVisible()
  await expect(page.getByRole('button', { name: /Timesheet ready: Jordan Lee/ })).toHaveAttribute(
    'aria-current',
    'true',
  )
})
