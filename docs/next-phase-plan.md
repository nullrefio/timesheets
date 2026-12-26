# Next phase: implementation plan

The redesign (steps 19-27) made timesheets.cc look like a product. This plan makes it behave like one
in a demo, covering email and text messages, accounts, faster entry, expenses, paging at real
volume, more states' overtime, a named payroll export, owner-level reporting and the "other
features" list. It continues the numbering in [`PLAN.md`](../PLAN.md) and
[`redesign-plan.md`](redesign-plan.md) (steps 28 onward). Same rules: read `C:\code\standards.md` first,
one step per commit, and if this plan and the standard disagree, **stop and ask**.

Scope excludes anything that needs a native mobile app (the Flutter app in D11 stays later). The
clinician web view stays responsive, and step 34 adds clock in/out in the browser.

---

## Ground rules for this phase (read before any step)

1. **The demo never shows its seams.** No UI string, API response, email, SMS, PDF, toast, empty
   state or public page may say "not implemented", "coming soon", "mock", "stub", "log-only",
   "TODO" or anything similar. If something is unfinished, it is either finished, hidden, or does
   its job through a real fallback. It is never labelled as missing.
2. **Reminders live in code only.** Use `// TODO(next-phase): <what and why>` (C#, TS) so they can
   be found with one grep (`grep -rn "TODO(next-phase)"`). Also record each one in the relevant
   `AGENTS.md` *Known gaps*, which is internal and never served. Do **not** copy gaps into
   `documentation/index.html` or any page the web server serves.
3. **Every capability is real when configured.** Where a feature needs an outside account (SES,
   Twilio, Stripe, Claude API, QuickBooks, GSA), build the real adapter against the provider's
   documented API, plus a fallback that keeps the demo working (see the "Delivery modes" note in
   step 28). Marketing copy only claims what the product does once its providers are configured,
   and never invents customer counts, testimonials or savings (redesign R26 rule stands).
4. **Keep the existing footer line** ("demonstration data only; amounts are gross"). It is about the
   data, not about missing features, and stays (decision N10).
5. Each step: migration (if any) per the "New entity" checklist and the risk-gauge migration
   workflow, service and tests, controller and `*ControllerIT` with a 401 test, regenerate
   `openapi.json` / `api-schema.d.ts`, website page and tests, mock data, and `AGENTS.md` updates.
   `npm run verify` and `dotnet test` pass at the end of every step.

**Before step 28:** `src/AGENTS.md` still says migrations have never been applied, but
`deploy-run.log` shows a completed deploy to timesheets.cc on 2026-10-26. Bring *Known gaps /
verification status* up to date first (what has actually run on PostgreSQL and Windows), so the
new steps start from the truth.

---

## 1. Decisions to confirm before step 28

| # | Decision | Recommendation |
|---|---|---|
| N1 | Email provider | **Amazon SES** (the server is on Lightsail/AWS), sent through `MailKit` over SMTP so the provider can be swapped, with HTML plus a plain-text alternative. |
| N2 | SMS provider | **Twilio** Messaging API over plain `HttpClient` (no SDK needed). US sending needs A2P 10DLC registration: a code TODO, never a UI note. |
| N3 | Delivery mode | `Notification:Mode` = `Live` \| `Capture`. In both modes every message is stored and appears in the recipient's in-app inbox. `Live` also hands it to SES/Twilio, except for recipients on a suppressed domain (`example.test` and the demo domains), which are stored only. The demo runs `Live` with the demo domains suppressed, so seeded users never bounce and real addresses really receive mail. |
| N4 | Paging | The standard's `PagingCriteriaModel` in, a paginated response out. Page size 25 by default, 100 at most. |
| N5 | Demo volume | MockData gets `Scale` (`Small` = today's shape, `Demo` = the default for `rebuild-db.bat`). `Demo` means 30 facilities in 8 states, 140 clinicians, 180 assignments and 26 weeks, which gives ~3,000+ timesheets, ~400 invoices and 12 payroll batches. Seeded RNG, dates relative to today, as now. |
| N6 | Overtime model | Replace the three hard-coded rules with a **rule definition** (daily thresholds, weekly threshold, seventh-day rule, consecutive-hours rule, 14-day 8/80 period), plus named presets per state. Facility `State` suggests the default for new assignments. |
| N7 | Named payroll layout | **ADP Workforce Now payroll data import (EPI CSV)** for W-2, with an earnings-code mapping screen; plus a **contractor payments CSV** for 1099 (QuickBooks Online bill import columns). The generic CSV stays. |
| N8 | AI paper-timesheet reading | Claude API (`claude-sonnet-5-5`, vision) behind `IDocumentExtractor`, key from `Ai__ApiKey`. Configure the key on the demo server. Without a key the upload still stores the scan as backup and opens an empty review grid (no claim of reading it). |
| N9 | Payments and accounting | **Stripe** Checkout/Payment Links for "Pay invoice" (test-mode keys on the demo server); **QuickBooks Online** as a CSV/IIF export now, with the OAuth API sync built behind `IAccountingSync` and enabled when app credentials exist. |
| N10 | POC footer | Keep (rule 4). |
| N11 | Multi-tenant | Last step (49), HireHub's tenant pattern. Confirm before starting: it touches every table. |
| N12 | Mileage rates | `mileage_rate` table, seeded with the IRS business rate (70.0¢ for 2025, 72.5¢ for 2026; IRS IR-2025-128), with per-facility bill and per-assignment pay overrides. |

---

## 2. Phase A: messages, accounts, volume

### Step 28: Email and text messages that work
The single most visible demo gap. Today `NotificationService` only logs.

- **Data:** `notification_message` (id, kind, channel `Email|Sms`, recipient user id, recipient
  address, subject, html body, text body, related entity type and id, created at, sent at, provider
  message id, provider status, read at) and `notification_preference` (user, kind, email on, sms on).
  Add `phone_e164` and `sms_opt_in_at` to `app_user` (copy from `clinician.phone` on migration
  where it parses).
- **Templates:** `Features/Notification/Templates/`, one Razor-free C# template per kind with shared
  branded HTML layout (logo, button, footer with the agency address from `InvoiceSettings`) and a
  ≤160-char SMS variant with a short link. Kinds: approval request, approval reminder, approved,
  rejected (with reason), correction requested or decided, invite, password reset, sign-in link,
  invoice issued (with PDF attached and pay link), credential expiring, weekly owner digest,
  clock-in reminder.
- **Short links:** `GET /a/{code}` → 302 to the approval page. The code maps to the approval token
  server-side, so a link fits in an SMS. Rate-limited like the approval link.
- **Senders:** `SesEmailSender` (MailKit SMTP), `TwilioSmsSender`, a `SuppressedDomains` filter,
  and a `NotificationDispatchJob` (every minute) that sends pending rows with retry and backoff.
  `INotificationService.Send` writes the row and returns, so it never throws into the approval
  (keeps the existing contract). Twilio status callback `POST /integration/twilio/status` updates
  `provider_status`. `// TODO(next-phase): A2P 10DLC brand/campaign registration before live US SMS.`
- **UI, inbox:** a bell in the sidebar or top bar with an unread count, plus `/messages`. The list
  on the left (sender avatar, subject or first line, time, channel icon) and the reading pane on
  the right. Emails render in an email-client frame (From, To, Subject, date, sandboxed HTML
  body). Texts render as phone-style message bubbles. Buttons inside a message work (Approve opens
  the approval page). Clinicians and approvers see their own; Admin sees everyone's under an
  "All messages" tab (filter by person, kind, channel).
- **UI, in context:** the timesheet history shows "Approval request emailed and texted to Dana
  Ruiz, 9:14 AM" with a link to the message. **Remind approver** shows which channels it used.
- **Settings:** `/settings/notifications` for each user (email or text per kind, phone number,
  SMS consent checkbox with the consent wording stored).
- **Mock data:** generate the messages the seeded history would have produced (requests,
  reminders, decisions, invoices) with matching timestamps, so every demo inbox is populated.
- **Tests:** templates render with no unreplaced tokens; suppressed domains never reach a sender;
  a sender failure leaves the approval committed and the row retryable; short links expire with
  their token.

### Step 29: Account lifecycle
Gaps found: no invite, no reset, an Admin sets passwords, no lockout, tokens not revocable, and no
users page in the website at all.

- **Invites:** `POST /user` gains `sendInvite` (default true). It creates the user with no password
  and emails an invite link (`SecureToken`, hash stored, 7 days, single use, `user_token` table with
  purpose `Invite|PasswordReset|SignInLink`). `/invite/:token` sets the password against
  `PasswordPolicy` and signs in. Admin can resend or revoke. Clinicians and approvers created by
  placement import (step 17) get invited automatically once their assignment is activated.
- **Forgot password:** `/forgot-password` → `POST /auth/password-reset` (always 202, no account
  enumeration, rate-limited per address and per IP) → email or SMS with a 1-hour link →
  `/reset-password/:token`. A reset revokes existing sessions.
- **Sign-in link** for Clinician and Approver roles: "Email me a sign-in link" on the login page
  (15 minutes, single use).
- **Lockout:** `failed_login_count`, `locked_until` on `app_user`. Five failures → 15 minutes,
  with a generic message and an email to the user ("someone tried to sign in").
- **Revocation:** `security_stamp` on `app_user`, carried as a claim and checked by the existing
  per-request database read. Changes on password change or reset, deactivate, or role change.
- **Users page:** `/settings/users` (Admin): list with paging, role, status (Invited, Active,
  Locked, Deactivated), last sign-in, actions (resend invite, reset password, unlock, deactivate or
  reactivate, change role, assign approver facilities). Profile page `/settings/profile` for
  everyone (name, phone, password, notification settings).
- **Login page:** keep the demo account buttons (they sign in directly, as now); add "Forgot
  password?" and "Email me a sign-in link".
- **Mock data:** a few users in Invited and Locked state, and a recent reset in the inbox.
- **Tests:** token single use and expiry, no enumeration, lockout window, stamp revocation, an
  invited user cannot sign in by password before accepting.

### Step 30: Paging and demo-scale data
- **API:** `GET /timesheets` and `GET /invoices` take `PagingCriteriaModel` (page, size, sort,
  direction) with their current filters plus `Search` (clinician, facility, invoice number), and
  return the paginated response with `totalCount`. Sort keys: week start, clinician, facility,
  status, hours, amount, submitted at (timesheets); number, facility, issued, due, total, status
  (invoices). Add the same to payroll batches, users and messages while there.
- **Board:** paging breaks "one request, group client-side". Add `GET /timesheets/board`, returning
  per status the count, hours and amount totals plus the first 25 cards (same filters). Each column
  gets "Load more" (`GET /timesheets?Status=X&page=n`). Column headers use the totals, not the
  loaded cards.
- **Website:** a `Pager` component (first, previous, "Showing 26-50 of 3,214", next, last, page
  size) and sortable headers. Page and sort live in the URL query string so links and Back work.
  TanStack `placeholderData: keepPreviousData`.
- **MockData `Scale`** per N5. Add states WA, OR, AK, CO, NV, TX, NY, FL alongside the current
  ones so step 36's rules all appear. Keep generation through the real services. If seeding gets
  slow, batch `SaveChanges`, but don't bypass the services. `MockData.Tests` assert the `Demo` shape
  (counts per status, every invoice status, at least one page of each list beyond page 3).
- **Indexes:** timesheet (status, week_start), (assignment_id, week_start); invoice (status,
  issued_at), (facility_id, period_start). Check the query plans on PostgreSQL with the `Demo` seed.
- **Tests:** page boundaries, a stable sort tiebreak on id, totals match the unpaged sum, and the
  Playwright board "Load more".

---

## 3. Phase B: the clinician's week

### Step 31: Faster entry
- **Week grid** (new default on the timesheet page, with the current list kept as "Detail"). One
  row per day in the facility zone: start, end, break, type, unit. Tab moves across, Enter saves the
  row, and empty rows are ignored. Overnight is inferred when end < start (shown "+1 day"). Totals
  per day and week update live. On narrow screens rows stack as day cards.
- **Shift templates:** `shift_template` (assignment, name, local start, duration minutes, break,
  shift type, unit). Seeded from the assignment's shift text on placement import when it parses
  ("7a-7p", "Nights 19:00-07:30"). Staff and the clinician can edit. Chips above the grid: "Days
  7a-7p", "Nights 7p-7a".
- **Apply to days:** pick a template, tick Mon-Sun, then Apply, which fills those rows.
- **Copy last week:** `POST /timesheet/{id}/copy-previous` copies the previous week's live entries
  (corrections resolved), shifted by 7 days, notes cleared. Refused per row on overlap, with the
  rest kept and a summary toast.
- **Repeat yesterday** button on today's row.
- **Bulk save:** `POST /timesheet/{id}/entries/bulk` (add, update and delete in one call,
  all-or-nothing, the same overlap and Draft rules as single entries) so the grid is one request.
- **Smart defaults:** a new row uses the clinician's last shift on this assignment; break defaults
  to the facility's usual (`facility.default_break_minutes`, new).
- **Tests:** DST week in the grid (the existing engine cases plus the grid's local-time
  conversion), overnight inference, bulk all-or-nothing, copy-previous across a rate change.

### Step 32: Expense corrections and mileage rates
What is wrong today:

1. **Mileage amount is typed by hand.** `Miles` is "informational; Amount is what is paid", so
   miles and amount can disagree and nobody checks.
2. **Pay and bill are the same number.** There is a billable flag but no bill amount, so markup,
   caps or a facility's own mileage rate can't be represented.
3. **No correction path after approval**, unlike shifts (D7), and no route onto the next invoice or
   payroll batch.
4. **No receipt rule:** nothing requires a receipt for large expenses.

Fix:

- **`mileage_rate`** (effective from, cents per mile, scope `Default|Facility(bill)|Assignment(pay)`),
  seeded per N12. For `Mileage`, the client sends miles (and optional from/to text); the server sets
  `pay_amount = miles × pay rate` and `bill_amount = miles × bill rate`, both rounded per D8. The
  amount field becomes read-only in the UI with the rate shown ("142 mi × $0.725").
- **Split amounts:** `expense.pay_amount`, `expense.bill_amount` (migration copies `amount` into
  both, then drops `amount` in the same migration with a data step). Non-mileage expenses default
  bill = pay. `facility.expense_markup_percent` and per-type caps (`expense_policy`: facility,
  type, max per day or per item, receipt required over amount, default $75) apply on save, with a
  clear validation message.
- **Corrections:** an `expense` row gets `adjusts_expense_id`, `is_void` and `correction_status`,
  mirroring shift corrections. The clinician requests one (reason required), the approver accepts
  or rejects in the same correction UI, and accepted deltas flow through `LedgerDelta`: onto the
  next invoice as a credit or debit line if the original was invoiced, and onto the next payroll
  batch as an adjustment line if it was paid.
- **Receipts:** a thumbnail preview in the expense row and the approval view. A required receipt
  blocks submit with a message pointing to the row.
- **Tests:** mileage maths at a rate change on 1 January; a cap exceeded; a correction after
  invoicing producing a credit line on the next invoice and an adjustment line on the next batch;
  void of an approved expense.

### Step 33: Attestation (sign on submit)
- The submit dialog gets "I certify these hours and expenses are accurate" and a typed full name
  that must match the profile name (case- and space-insensitive). The server stores
  `timesheet_attestation` (timesheet, user, typed name, statement text version, instant, IP, user
  agent).
- Approver decisions get the same treatment (approve = attest, with the approver's typed name
  optional per facility setting `facility.approver_attestation`).
- Shown in the history and on a new **Timesheet backup PDF** (`GET /timesheet/{id}/pdf`: entries,
  expenses, attestation, approval trail), which is attached to the invoice email and downloadable
  from the invoice.

### Step 34: Clock in / clock out (web)
- On `/week`, a big **Clock in** button for today's assignment becomes **Clock out** with a
  running timer, and an optional **Start break / End break**. It writes a `clock_punch` (instant,
  kind, optional lat/long and accuracy from the browser Geolocation API when the user allows).
  Clock out creates or updates the day's `shift_entry` (break minutes = summed breaks).
- **Geofence:** `facility.latitude`, `longitude`, `geofence_meters` (default 300; geocode from ZIP
  via `Nullref.GeoLocation` where there's no address-level data). A punch outside the fence is
  allowed but flagged (step 40 shows it to the approver). Without location permission, the punch
  is recorded with "location not shared".
- A reminder text is sent if clocked in for more than 14 hours, or if a template shift started 30
  minutes ago with no punch (opt-in, `ClockReminderJob`).

### Step 35: Paper timesheet upload
- On the timesheet page, **Upload facility timesheet** (PDF, JPG, PNG, HEIC, ≤10 MB). It is stored
  as `timesheet_document` (same storage as receipts) and always attached to the timesheet as
  backup.
- With N8 configured: `IDocumentExtractor` sends the image to Claude with a strict JSON schema
  (dates, start, end, break, unit, signer name, confidence per row). The result opens in the week
  grid as **unsaved suggestions** highlighted for review, with low-confidence cells marked and
  side-by-side with the scan. Nothing is saved until the clinician presses Save.
- Without a key: the scan is stored and the grid opens beside it for manual entry.
  `// TODO(next-phase): configure Ai__ApiKey on every environment that demos this.`
- **Tests:** schema validation of the model output (reject malformed, never auto-save), a stubbed
  extractor in service tests, a file type and size check.

---

## 4. Phase C: pay rules and compliance

### Step 36: Overtime rules for more states
Today: `None`, `Weekly40`, `CaliforniaDaily` (without its weekly-40 part). Healthcare agencies hit
three more patterns: other daily-overtime states, consecutive-hours rules, and the hospital **8/80**
arrangement (FLSA §7(j)).

- **Model:** `OvertimeRuleDefinition` (Infrastructure, pure): `DailyOtAfter`, `DailyDtAfter`,
  `WeeklyOtAfter`, `SeventhDay` (OT first 8, DT after), `ConsecutiveHoursOtAfter`, `Period`
  (`Week` | `FourteenDays` with `PeriodOtAfter`). Precedence follows the California method already
  in `pay-rules.md`: daily first, then weekly on the remaining regular hours, never counting an
  hour twice.
- **Presets** (append to `OvertimeRuleConstants`, never renumber): `CaliforniaDaily` (now with
  weekly 40), `AlaskaDaily` (over 8/day, over 40/week), `ColoradoDaily` (over 12/day, over 12
  consecutive hours, over 40/week), `NevadaDaily` (over 8 in a 24-hour period, only when the
  regular rate is under 1.5 × the Nevada minimum wage, otherwise weekly 40; store the threshold
  wage as a dated setting), `EightEighty` (over 8/day and over 80 per 14-day period; needs
  `assignment.period_anchor_date`; the engine looks at the paired week), `Weekly40` (all other
  states).
- **Verify first:** for each preset, re-read the state labour department's current rule, then
  write it into `docs/pay-rules.md` as a new section with worked examples and source links. Each
  example becomes a test. Anything ambiguous goes into §8 *Not covered*, not into code.
- **Defaults:** `state_overtime_default` (state → preset), used to pre-select the rule for a new or
  imported assignment from the facility's state. Staff can override, and the override is recorded
  in the assignment history.
- **UI:** the Pay rules page lists every preset with its thresholds and a worked example rendered
  from the same definition the engine uses (no duplicated text). The assignment form shows the
  facility's state default and why.
- **Re-run:** changing a rule re-calculates only Draft, Submitted and Rejected timesheets;
  Approved and later go through a correction (D7).

### Step 37: Stipends and per diem
- **Rate types:** append `MealsStipend`, `HousingStipend`, `PerDiem` to `RateTypeConstants`, with
  unit `Day` or `Week`, plus pay and bill rates on the rate card like any other line.
- **GSA table:** `gsa_per_diem` (fiscal year, state, county or city, lodging by month, M&IE).
  Seeded with a snapshot for the demo facilities' locations. A `GsaRefreshJob` uses the GSA Per
  Diem API when `Gsa__ApiKey` is set. The rate card editor shows "GSA FY2026 max for Sacramento:
  lodging $X / M&IE $Y" next to the stipend fields and warns above the maximum.
- **Engine:** stipend days come from days with a worked shift (or the full week for weekly
  stipends, prorated on partial first and last weeks). They produce calculated lines like any
  other rate type, so invoices and payroll pick them up with no extra work. Payroll lines carry a
  `non_taxable` flag for the export mapping. Tax-home eligibility is out of scope (gross only, as
  stated in PLAN.md) and goes in `pay-rules.md` §8.

### Step 38: Credentials gate
- `credential_type` (name, e.g. RN licence, BLS, ACLS, PALS, TB test, flu shot, background check;
  requires state yes or no) and `clinician_credential` (type, state, number, issued, expires,
  document upload, verified by, verified at). `assignment_requirement` (assignment or facility
  defaults → required credential types).
- **Gate:** submitting a timesheet with a shift on a day when a required credential was expired or
  missing is blocked, naming the credential and date. `facility.credential_gate` = `Block` |
  `Warn`. Staff with a new permission `CredentialOverride` can override with a reason
  (approval_event).
- **Reminders:** `CredentialExpiryJob` emails or texts the clinician and their account manager at
  30, 14 and 7 days before expiry.
- **UI:** a Credentials tab on clinician detail (staff), "My credentials" for clinicians (upload
  a renewal), and a Credentials expiring card on the Overview (step 43).

---

## 5. Phase D: approvals

### Step 39: Approver tools
- **Bulk approve** on `/approvals`: checkboxes, select all on page, Approve selected (each one still
  writes its own approval_event and attestation). Reject stays one at a time (it needs a reason).
- **Delegation:** `approver_delegation` (from approver, to approver, facility, start, end). During
  the window, requests and reminders go to both, and either can decide. Set from the approver's
  profile ("Out of office").
- **Backup approvers:** `facility_approver.rank` (primary, backup). Escalation is part of
  `ApprovalReminderJob`: after 2 days, remind the primary; after 4, also send to the backups; after
  6, alert the account manager.
- **Approve by text:** the request SMS carries the short link (step 28). An optional "Reply YES to
  approve" uses Twilio inbound `POST /integration/twilio/inbound`: it matches the sender's
  verified phone to the approver plus their single newest pending request. If there is more than
  one, it replies with links instead. Disabled per facility by default (`facility.sms_reply_approval`).
- **Tests:** delegation window boundaries; escalation timeline with `IDateService`; a YES from an
  unknown number does nothing; a YES with two pending requests approves nothing.

### Step 40: Anomaly flags
- `TimesheetAnomalyDetector` (pure, Infrastructure) runs on submit and on every recalculation and
  stores `timesheet_flag` (kind, severity, entry id, message). Kinds: shift over 16h; under 8h
  between shifts; overlap with another assignment of the same clinician; hours more than 20% over
  the template schedule; a 6h+ shift with no break; a punch outside the geofence; a credential
  override; expenses over policy; a weekend or holiday shift without a holiday rate line.
- Flags show as chips on the board card, a "Review" panel on the timesheet page for approvers and
  staff, and a filter "Flagged" on the board and lists. An approver can acknowledge a flag with a
  note (stored). Flags never block anything except what step 38 already blocks.

---

## 6. Phase E: money out

### Step 41: ADP Workforce Now export (named payroll layout)
- **Layout registry:** `IPayrollExportLayout` (`Key`, `DisplayName`, `FileName(batch)`,
  `Write(batch, mapping)`). Layouts: `Generic` (current `PayrollCsv`), `AdpWorkforceNow`,
  `ContractorPayments`.
- **ADP:** per ADP's payroll data import ("EPI") CSV: company code, batch id, file number, then
  regular hours, overtime hours, and coded hours or earnings columns (`Hours 3 Code/Amount`,
  `Earnings 3 Code/Amount`, …), one row per employee per batch, with a file name like
  `EPI{co}{batch}.csv`. Obtain ADP's current column spec and record it in
  `docs/payroll-layouts.md` before coding. Unknowns stay as TODOs in code, not as guesses in the
  file. W-2 only.
- **Mapping:** `payroll_export_setting` (company code, batch id prefix) and `payroll_code_map`
  (rate type or expense type or stipend → ADP hours or earnings code, e.g. REG, OT, DT, CALL, MIL,
  HSG). `clinician.payroll_file_number` (new, editable on clinician detail, seeded). The export
  refuses with a named list if any clinician lacks a file number or any line lacks a code.
- **1099:** `ContractorPayments` CSV in the QuickBooks Online bill import shape (vendor, bill
  date, due date, account, amount, memo with week and assignment) for contractor lines.
- **UI:** on the Payroll batch page, **Export** opens a dialog: choose layout, preview the first 20
  rows as a table exactly as the file will be, warnings, then Download. `/settings/payroll` holds
  the mapping table with sensible seeded defaults so the demo works first click.
- **Tests:** golden-file tests per layout from a fixed batch, formula-injection guard
  (`CsvFormat`) applies, a missing mapping is refused with names.

### Step 42: Invoices that get paid
- **Send invoice:** Issue gains "Email to billing contact" (default on). It sends the template
  from step 28 with the invoice PDF and timesheet backups (step 33) attached. `facility.billing_contacts`
  (several, with cc).
- **Pay online:** with N9 Stripe configured, issuing creates a Checkout Session or Payment Link
  (card and ACH) stored on `invoice.payment_url`. The email button and the PDF carry it. Webhook
  `POST /integration/stripe` (signature verified) → `invoice_payment` (amount, method, provider
  id, received at); a full payment marks the invoice Paid. Partial payments are recorded and shown;
  the receivable shrinks by the paid amount.
- **Manual payments:** "Record payment" (amount, date, method, reference) replaces the bare "Mark
  paid", so DSO (step 43) uses real dates.
- **Accounting:** `IAccountingSync` with `QuickBooksOnlineSync` (OAuth 2, customers ↔
  facilities, invoices, payments), enabled when credentials exist. Until then, **Export to
  QuickBooks** (invoice CSV in QBO import shape, plus IIF for Desktop) on the Invoices page for a
  date range. `// TODO(next-phase): register the QBO app and switch on API sync.`
- **Dunning:** `InvoiceDueJob` emails the billing contact 3 days before due, on due, and 7 and 14
  days after (per-facility on or off).

---

## 7. Phase F: what the owner sees

### Step 43: Overview additions
Extend `GET /report/summary` (same permission rules: bill or pay figures null without the view
permissions) and the Overview page. Add `assignment.account_manager_user_id` (seeded) so "by
recruiter" has data.

| Card | Contents |
|---|---|
| **Margin by…** | Switch: facility / clinician / account manager. Table of billed, pay, margin $, margin %, 12-week sparkline, sorted by margin $. Clicking a row filters the board. |
| **Cash forecast** | Next 30/60/90 days: open invoices by due date (adjusted by each facility's average days late), plus approved-not-invoiced at bill value expected after the next invoice run, plus submitted at bill value weighted by the historical approval rate. Stacked bars per 30-day bucket with the actual collected line for the last 90 days. |
| **DSO** | Days sales outstanding (rolling 90 days, from issued and payment dates), trend vs previous period, and per facility in the facilities table. |
| **Revenue at risk** | Dollar value stuck in each stage: Draft past week end, Submitted > 2 days, Rejected, Approved not invoiced, Overdue. Each is a link to the filtered board or invoice list. Headline: "$48,210 waiting on 6 approvers". |
| **Cycle time** | Median and 90th percentile days for shift end → submitted → approved → invoiced → paid, as a horizontal segmented bar, with the 12-week trend. |
| **Overtime exposure** | OT and DT share by facility and clinician; flags facilities where OT is paid but the rate card has no OT bill line, or the bill multiplier is below the pay multiplier (margin leak). |
| **Assignment runway** | Assignments ending in the next 30 or 60 days with weekly billed run-rate and the revenue at stake, plus an "Extend" action (opens the assignment) — and HireHub extension status where imported. |
| **Credentials expiring** | Count and list, next 30 days (step 38). |
| **Flags** | Open anomaly flags by kind (step 40). |

- Period switch (4 / 12 weeks / YTD) applies to all. Each new chart follows the existing
  accessibility rules (accessible name plus a table fallback). Server-side aggregation only (R3).
- **Tests:** each figure against hand-computed values on a small `Scenario`, and permission nulls.

### Step 44: Audit trail
- `/audit` (Admin, Billing, Viewer) and an **Audit** tab on timesheet, invoice and assignment.
  It is a time-ordered union of approval events, corrections, attestations, rate card changes,
  rule overrides, invoice issue, void and payment, payroll exports and user admin actions (add
  `audit_event` for the ones not already recorded). It shows actor, role, IP, before and after for
  edits. Filters, paging (step 30), CSV export.
- **Invoice line drill-down:** from any invoice line, open "Where did this come from" (shift
  entries, rate line used, rule applied, approver, attestation).

### Step 45: Weekly owner digest
- `WeeklyDigestJob` (Monday 07:00 agency time) emails Admin and opted-in staff a one-page digest:
  KPI row, revenue at risk, cash forecast, top and bottom 5 margin, credentials expiring. The PDF
  is attached (PDFsharp, the same renderer as invoices) and the email links to the Overview.
  Preview and "Send me one now" on `/settings/notifications`.

### Step 46: Clinician earnings
- `/earnings` for clinicians: this week's projected gross (from Draft or Submitted lines), last
  pay, year-to-date gross by rate type and stipends, upcoming pay date (from the payroll schedule
  setting), and a per-week table that opens the timesheet. Gross only, with the existing wording
  that tax and withholding belong to the payroll provider. Pay figures only, never bill rates.

### Step 47: Facility client portal
- Extend the Approver role into a facility portal (new permission set, same role or a new
  `FacilityViewer` role, appended): `/facility` home with their spend by week and unit, open and
  paid invoices with PDFs and Pay buttons (step 42), the clinicians currently on assignment there
  with their credential status (valid or expiring, no documents), and approvals. Bill amounts
  visible, pay amounts never (existing rule). Scoped by `facility_approver` like today.

---

## 8. Phase G: the public site

### Step 48: Marketing that shows the messages
- **Hero:** keep the product preview and add, overlapping it, an **approval email** card (inbox
  chrome, subject "Timesheet ready: Jordan Lee, Oct 19-25 · 36.0 h", Approve and Review buttons)
  and a **text-message bubble** ("Jordan Lee's timesheet for Oct 19-25 is ready: 36.0 h. Approve:
  ts.cc/a/7Kq2"). Both are rendered by the same template code as step 28 (fed demo data at build
  time) so the marketing and the product never drift.
- **How it works:** the four steps become a story told through messages: the clinician gets a
  Friday text ("Your week is ready to submit"), the approver gets the email, approves in one tap,
  billing gets "Invoice INV-2026-0142 issued", the facility gets the invoice with a Pay button.
  Each step pairs a short caption with the message mock-up.
- **Feature pages** (What it does, Why) add the capabilities from this phase: paper timesheet
  reading, clock in, credentials gate, state overtime presets, ADP export, online payment, owner
  digest. Only capabilities that exist; no numbers that aren't demo-scale facts.
- **ROI section:** an interactive calculator (clinicians, timesheets per week, minutes per
  timesheet today, days to invoice today) that shows hours of admin saved and cash brought forward
  using the formula on screen and the user's own inputs. No invented averages; defaults are blank
  or clearly the visitor's.
- **Demo CTA:** "Open the live demo" and "See the inbox": sign in as the approver and land on
  `/messages` with the newest approval request open.
- Playwright: hero renders both mock-ups; ROI calculator maths; demo CTA lands on the inbox.

---

## 9. Phase H: platform

### Step 49: Multi-tenant (confirm N11 first)
- Copy HireHub's tenant pattern: `tenant` table, `tenant_id` on every tenant-owned table (all of
  them except `tenant` and global reference data: `mileage_rate` default, `gsa_per_diem`,
  `state_overtime_default`, `credential_type` system rows), an EF global query filter from the
  user context, tenant resolution by subdomain (`{agency}.timesheets.cc`) with the main domain for
  marketing and sign-in routing.
- Per-tenant settings move out of configuration: `InvoiceSettings`, payroll export settings,
  notification sender identity (SES verified domain per tenant, or a shared default), branding
  (logo and primary colour used by email templates and PDFs).
- Invoice number counter per tenant per year. Approval and short links resolve the tenant from the
  token.
- MockData seeds two tenants (the current agency plus a smaller second one), so the demo can show
  isolation. Tests: cross-tenant reads return 404, not 403; every query in `Services.Core` is
  covered by a convention test that fails if an entity lacks the filter.
- nginx: wildcard server name and certificate on the shared server
  (`deploy/README-shared-server.md` update). `// TODO(next-phase): wildcard DNS and cert.`

### Step 50: Tests, polish, docs
- Playwright against the live API with the `Demo` seed: grid entry and copy last week; submit
  with attestation; approve from the inbox message; bulk approve; issue and email an invoice; pay
  in Stripe test mode; ADP export preview; reset password from the inbox; paging on both lists.
- Visual pass at 1440, 1024 and 390 in light and dark on every new page, plus email templates
  checked in a narrow (mobile mail) and a wide viewport, and in dark-mode mail clients.
- `grep -rn "TODO(next-phase)"` matches the *Known gaps* in the `AGENTS.md` files, and
  `grep -rniE "not implemented|coming soon|stub|mock|log-only"` over `src/Nullref.Timesheets.Website/src`
  (excluding tests) and the template folder finds nothing user-visible.
- Update `documentation/tech-docs/` (api, data-layer, pay-engine, integrations, security,
  web-app) and the feature tour `documentation/index.html` (capabilities only).

---

## 10. Definition of done
- `dotnet build` / `dotnet test` and `npm run verify` pass; Playwright passes against the live API
  with the `Demo` seed.
- Every worked example added to `docs/pay-rules.md` (states, stipends) is a passing test, each
  state rule cites its source.
- A seeded demo user of each role has a populated inbox, and every message's buttons work.
- No user-visible text anywhere admits a missing feature; every gap is a `TODO(next-phase)` in
  code and a line in an `AGENTS.md`.
- Lists of timesheets and invoices page, sort and search at `Demo` scale with no request over
  300 ms on the Lightsail instance.
