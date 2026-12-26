# Nullref.Timesheets: implementation plan

Timesheets & Invoicing runs the back office of a live assignment. Clinicians record shifts and
expenses, facility managers approve them, approved time becomes a facility invoice at the bill
rate and a payroll export at the pay rate. It is a proof of concept, not
a live service. It **calculates gross hours and amounts only**; tax, withholding and payment
belong to the payroll provider and accounting system it exports to.

Read order for whoever implements this: `C:\code\standards.md`, then
this file. If this plan and the
standard disagree, **stop and ask**. Don't improvise.

---

## 0. What exists today (reuse, don't rebuild)

| Where | What it gives this project |
|---|---|
| `C:\code\HireHub` + its `Integrations.Hirehub` | The pattern for pulling placed candidates and job details in from another platform. |
| `C:\code\pdf-generator`, `C:\code\pdf-render` | Candidates for rendering invoice PDFs. Step 1 picks one. |
| `C:\code\Nullref.GeoLocation` | Facility ZIP → time zone, if a facility record lacks one. |

---

## 1. Decisions to confirm before step 2

| # | Decision | Recommendation |
|---|---|---|
| D1 | Tenancy | **Single-tenant**. |
| D2 | Who signs in | Agency staff (Admin, Billing, Payroll, AccountManager, Viewer), clinicians, and facility approvers. |
| D3 | Facility approval | Approvers get an account **and** can approve a single timesheet from an emailed private link (opaque token, hash stored only, expires in 7 days, single use, §21). |
| D4 | Where assignments come from | Phase 1: created by staff in this app. Phase 4: imported when a recruiting application reaches `Hired` / a HireHub placement is made. |
| D5 | Time | NodaTime throughout: shifts stored as `Instant` start and end plus the facility's `DateTimeZone`; the timesheet week is a `LocalDate` range in the facility's zone, week start configurable per facility. Overnight and daylight-saving shifts are tested explicitly. |
| D6 | Rates and overtime | Rate cards per assignment: regular, overtime, holiday, on-call, call-back, and flat per-shift or per-day rates. Overtime rule is chosen per assignment: `None` (typical for 1099 locums physicians), `Weekly40` (federal), `CaliforniaDaily` (over 8 and 12 in a day, and the 7th day). Other state rules are a recorded gap. |
| D7 | Corrections | **Approved time is never edited.** A correction is an adjustment entry that reverses and replaces, with a reason, approved again. Invoiced time is locked; a correction after invoicing appears on the next invoice as a credit or debit line. |
| D8 | Money | `decimal` stored as `numeric(12,2)`, USD only, rounding half away from zero at line level, recorded in `AGENTS.md`. |
| D9 | Invoice numbers | Gap-free sequence per year from a database sequence, assigned only when an invoice is issued, never on draft. |
| D10 | Payroll export | A documented generic CSV first; one named provider layout later, chosen in step 1. No payroll is run here. |
| D11 | Mobile | A responsive clinician web view first; a Flutter app later per the standard's mobile section. |
| D12 | Ports and pins | API `6280`, website `5724`; `Nullref.*` 2026.922.700, MediatR 11.x. |

---

## 2. Target solution layout

| Project | Holds |
|---|---|
| `Nullref.Timesheets.Domain.Types` | `TimesheetStatusConstants`, `ShiftTypeConstants`, `RateTypeConstants`, `OvertimeRuleConstants`, `ExpenseTypeConstants`, `InvoiceStatusConstants`, `UserRoleConstants`, `PermissionConstants`, `DatabaseConstantValues` |
| `…Infrastructure` (+ `.Tests`) | Settings, auth helpers, `StandardConfig`, `SecureToken`, money rounding helper |
| `…DataStorage` / `…DataStorage.Migrations` | Entities, context, migrations (including the invoice-number sequence), runner |
| `…Integrations.Hirehub` | Import of placements as assignments (phase 4) |
| `…DataStorage.Services.Core` (+ `.Tests`) | Feature slices, pay calculation engine, `RecurringJobs/` |
| `…MockData` / `…MockData.TestHarness` | Seeded assignments, timesheets at every status, invoices |
| `…WebsiteApi` (+ `.Tests`, `.ValidatorTests`) | REST API and tests |
| `…Website` | React 18 + Vite + TanStack Query |

---

## 3. Data model (first cut)

| Table | Purpose |
|---|---|
| `app_user` | Staff, clinician and approver accounts with role |
| `clinician` | Name, NPI, worker type (W-2 or 1099), email |
| `facility` / `facility_approver` | Client facility (time zone, week start, billing contact) and who may approve |
| `assignment` | Clinician × facility, start and end dates, overtime rule, external reference (recruiting system / HireHub) |
| `rate_card` / `rate_line` | Pay and bill rate per rate type for an assignment, with effective dates |
| `holiday` | Holiday calendar per facility |
| `timesheet` | One per assignment per week: status (`Draft`, `Submitted`, `Approved`, `Rejected`, `Invoiced`) |
| `shift_entry` | Start and end `Instant`, unpaid break minutes, shift type, unit, note; `adjusts_entry_id` for corrections |
| `approval_event` | Every submit, approve, reject and correction, with actor, time and reason |
| `approval_link` | Emailed approval token hash, expiry, used at |
| `expense` / `expense_receipt` | Mileage, travel, lodging; billable flag; receipt file |
| `calculated_line` | Engine output per timesheet: rate type, hours or units, pay amount, bill amount |
| `invoice` / `invoice_line` | Facility invoice for a period: number, status (`Draft`, `Issued`, `Paid`, `Void`), lines from calculated lines and billable expenses |
| `payroll_batch` / `payroll_batch_line` | A pay-period export and its rows |

---

## 4. Phase 1: foundation

### Step 1: Verify before writing code
- Choose the PDF library (`pdf-generator` or `pdf-render`, see §0) and the named payroll layout (D10).
- Write `docs/pay-rules.md`: the federal 40-hour rule and the California daily rule as implemented, with worked examples that become test cases.
- Confirm which recruiting system / HireHub data marks a placement and its dates (for D4, phase 4).
- **Done when** both docs exist and D1–D12 are answered.

### Step 2: Solution skeleton
- Standards §28 "New platform": `.slnx`, `Directory.Packages.props`, csprojs, `GlobalUsings.cs`, `InternalsVisibleTo`, `src/AGENTS.md`, per-project `AGENTS.md` + `CLAUDE.md` pointers.
- **Done when** `dotnet build` passes.

### Step 3: Domain.Types, entities, context, migrations
- Enums, every table in §3 per the "New entity" checklist, `SCHEMA.md`, `DataMigrationContext`, `InitialCreate` (with the invoice-number sequence), runner. Local database `ts`.

### Step 4: Service foundation and auth
- `ServiceBase`, `IServiceConfiguration`, `IDateService`, user context, local JWT login, roles and permissions. Resource checks in the service: clinicians see their own assignments; approvers see only their facility's timesheets.

---

## 5. Phase 2: time and approval

### Step 5: Facilities, assignments, rate cards
- `Features/Facility`, `Features/Assignment`, `Features/RateCard`. A rate card cannot overlap another for the same rate type and dates.

### Step 6: Shift entry
- `Features/Timesheet` and `Features/ShiftEntry`: clinicians add, edit and delete entries while `Draft`; entries cannot overlap; a shift is filed under the week of its start in the facility's zone.
- Submit moves `Draft` → `Submitted` and writes an `approval_event`.

### Step 7: Approval
- Approve or reject with a reason, in the app or through the emailed link (D3).
- Corrections per D7: an adjustment entry, a new approval, history kept.
- `RecurringJobs/ApprovalReminderJob` (daily): reminds approvers of timesheets waiting more than two days. Notifications go through an `INotificationService` seam (log-only in the POC).

### Step 8: Expenses
- `Features/Expense`: add with receipt, approve with the timesheet, billable flag.

---

## 6. Phase 3: money out

### Step 9: Pay calculation engine
- One pure service, `CalculateTimesheet(timesheet)`, that writes `calculated_line` rows: splits hours into regular, overtime and holiday by the assignment's overtime rule (D6), applies rate cards by effective date, and produces both pay and bill amounts.
- Re-run on every approval; never by hand.

### Step 10: Invoicing
- `Features/Invoice`: build a draft for a facility and period from approved, uninvoiced timesheets and billable expenses; issue (assigns the number, locks the timesheets as `Invoiced`); void (unlocks, keeps the number, records why).
- PDF rendering with the library chosen in step 1.

### Step 11: Payroll export
- `Features/PayrollBatch`: build a batch for a pay period from approved time; export the generic CSV (and the named layout once chosen). A timesheet is in at most one batch.

---

## 7. Phase 4: API, tests, data, website, integration

### Step 12: REST API
- `AppControllerBase` + `_mediator.Send`, Swagger, permissions, rate limiter on the approval link, exception mapping; `ApiSpecTest` keeps `Website/openapi.json` current.

### Step 13: Tests
- Pay engine tests from every worked example in `docs/pay-rules.md`, plus: an overnight shift across a week boundary; a shift across a daylight-saving change; a rate change mid-week; a correction after invoicing producing a credit line.
- Service tests: approved entries cannot be edited; an approval link works once; an approver cannot see another facility's timesheet; invoice numbers have no gaps when a draft is deleted.
- `*ControllerIT` per controller with a 401 test; `ValidatorTests` (§25).

### Step 14: Mock data
- Ten facilities in at least three time zones including California, 40 assignments mixing W-2 hourly nurses and 1099 locums physicians, twelve weeks of timesheets at every status, issued and paid invoices, two payroll batches. Seeded RNG, dates relative to today.

### Step 15: Website
- Generated client, `lib/queries.ts`, lazy routes, design tokens, `StatusBadge`, `verify` script.
- Clinician: this week's timesheet (phone-first), expenses, history.
- Approver: queue, timesheet detail, approve or reject; the single-timesheet page reached by the emailed link.
- Staff: assignments and rate cards, timesheet status board, invoice builder and PDF preview, payroll batches.
- Every page footer states that this is a proof of concept.

### Step 16: Website tests
- Vitest (hours formatting across time zones, totals) and Playwright (enter a week, submit, approve by link, issue an invoice).

### Step 17: Assignment import
- `Integrations.Hirehub` (and a recruiting-system hook) creates a draft assignment when a placement is made; staff complete the rate card.

### Step 18: Documentation and deploy
- `documentation/index.html` feature tour and `documentation/tech-docs/`; `deploy/` from the standard pattern.

---

## 8. Definition of done
- `dotnet build` / `dotnet test` pass on Windows; migrations applied to PostgreSQL; seeded.
- Every worked example in `docs/pay-rules.md` is a passing test.
- `npm run verify` and Playwright pass against the live API.
- Every `AGENTS.md` has an honest "Known gaps / verification status", including the state overtime rules not implemented.
