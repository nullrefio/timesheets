# AGENTS.md - Nullref.Timesheets.DataStorage.Services.Core

Business logic. Read [`../AGENTS.md`](../AGENTS.md) and `C:\code\standards.md` first.

## Rules

- Every service derives from `ServiceBase`, takes `IServiceConfiguration` as its first constructor argument,
  is `[ScopedLifetime]`, has no `Async` suffix and never takes the caller as a parameter. The caller is
  `_userContextService.UserId` (an `AppUser.Id`).
- Interface methods carry `[QueryMethod]` or `[CommandMethod]`; the CommandQueryGenerator turns them into MediatR
  requests and handlers.
- Authorise in the service, not only on the controller: `RequirePermission(...)` for what kind of thing,
  then ownership or facility scope for which one. Clinicians see their own data; approvers see only their
  facilities (`GetCallerClinicianId`, `GetCallerFacilityIds`). Return 403 (`ForbiddenException`), or 404 when
  existence itself should not leak.
- Time comes from `_dateService` / `Now`, never `DateTime.UtcNow`. Models use NodaTime types.
- `UserContextModel` is registered by hand by the API, not by attribute.

## Layout

`Features/<Feature>/Models`, `Services`, `Utilities`. Currently: `Auth`, `User`, `Clinician`, `Facility` (with approvers and holidays), `Assignment`, `RateCard`, `Timesheet`, `ShiftEntry`, `Expense`, `PayCalculation`, `Approval`, `Correction`, `Notification`, `Invoice`, `PayrollBatch`; plus top-level `RecurringJobs/`.

- `VisibleAssignments()` (on `DatabaseService`) is the one place the assignment scope rule lives: staff all, clinician own,
  approver their facilities. Anything hanging off an assignment starts from it.
- Rates are nulled by permission in the model (`PayRate` needs `PayRateView`, `BillRate` needs `BillRateView`).
- Multi-argument service methods (`Update(Guid id, SaveXModel model)`) are fine for the generator; the id is a route value.

## Timesheets and shifts

- One timesheet per (assignment, week); `Open` creates it on first use. The week is seven local dates from the
  facility's week-start day, in the facility zone (`FacilityCalendar`).
- A clinician edits entries while the timesheet is `Draft` or `Rejected` (`IsEditable`). Everything after approval is a
  correction (step 7), never an edit.
- Shift times cross the API as facility-local `LocalDateTime`; the database stores UTC instants. Ambiguous or skipped
  local times (daylight-saving edges) resolve leniently: the earlier instant, or shifted forward past the gap.
- `Effective(...)` (in `ShiftEntry/Utilities`) is the one definition of which entries count: not void, not a pending or
  rejected correction, not replaced by an approved correction. Totals and the pay engine use it.
- Overlap is checked across all of the clinician's assignments, not just the timesheet.
- `VisibleTimesheets()` (on `DatabaseService`): staff all, clinician own, approver submitted-and-later at their facilities.

## Approval, corrections, notifications

- `ApprovalService` (signed-in) and `ApprovalLinkService` (anonymous token) both change state through `ApprovalRules`, so
  the two paths cannot drift. Every decision appends an `approval_event` (who, when, via link or not, reason).
- Link tokens: 256-bit, only the SHA-256 hash is stored, 7 days, single use. Unknown, expired, used or deactivated-approver
  tokens all give the same 404. A decision spends every outstanding link of the timesheet.
- Rejecting needs a reason (`RejectModel`); a rejected timesheet is editable again and can be resubmitted.
- Corrections (D7): a new `shift_entry` with `adjusts_entry_id` (replace), none (add missed time) or `is_void`, status
  `Pending`. Only `Approved` and `Invoiced` timesheets take them. Pending and rejected corrections are ignored by
  `Effective()`. A withdrawn correction is kept as `Rejected`.
- `INotificationService` is the only way to tell a person something. `NotificationService` is log-only (the body, which can
  hold an approval link, is logged at Debug only).
- `RecurringJobBase`/`ApprovalReminderJob`: no scheduler package exists in the feed, so jobs are scoped classes with a
  `CronExpression`; `CronSchedule` reads it (`*`, numbers, lists, ranges, steps; seconds must be 0 or `*`) and the API's
  `RecurringJobHostedService` runs the due ones every minute. Jobs have no interface, so the attribute installer does not register
  them by type: the host builds them with `ActivatorUtilities`.
- `IApprovalRequester` is an internal seam (no `[CommandMethod]`): it is not an API operation.

## Expenses

- Expenses and receipts belong to a timesheet and follow its edit rule (clinician, `Draft` or `Rejected`); they are approved
  with the timesheet and locked after. No mileage-rate table: miles and amount are entered. Billable expenses pass through at cost.
- Receipts: PDF/JPEG/PNG, 5 MB, 5 per expense. The file's first bytes decide the type (`ReceiptFiles.SniffReceiptType`), not the
  declared content type. Listings project receipt columns so file bytes are never loaded for a list.

## Pay calculation

- The rules are in `Nullref.Timesheets.Infrastructure/PayEngine/PayCalculator` (pure, no EF) and specified in
  `docs/pay-rules.md`. `PayCalculationService.CalculateTimesheet` loads the effective shifts, rate cards and holidays,
  runs it and replaces the timesheet's `calculated_line` rows. It is internal (no `[CommandMethod]`): never run by hand.
- Called on every approval (before the decision is staged, so an unpriceable timesheet is not approved and the error names the
  missing rate) and after every approved correction.
- `TimesheetPayService.GetPay` returns the stored lines; pay figures need `PayRateView`, bill figures need `BillRateView`, the
  other is null.

## Invoicing

- `InvoiceBuilder.Build` turns a facility and period into lines: approved-timesheet pay lines (bill rates), billable expenses, and
  credit/debit adjustment lines (`LedgerDelta`) for timesheets corrected after an earlier issued invoice. `Signature(line)` is the
  comparison key.
- Lifecycle: Draft -> Issued -> Paid, or Issued -> Void. A draft is a snapshot; `Rebuild` refreshes it. `Issue` refuses a stale
  draft (stored signatures vs a fresh build), takes the next number from `invoice_number_counter` (`IInvoiceNumberGenerator`,
  `UPDATE ... RETURNING`, gap-free because it shares the issuing transaction), sets `INV-{utc year}-{seq:D5}`, due date = issue
  date + facility `PaymentTermsDays`, and locks the timesheets as `Invoiced`.
- `Void` keeps the number, records the reason and returns timesheets to `Approved`. Refused for a Paid invoice, and while a later
  issued/paid invoice carries adjustment lines for the same timesheets.
- Reads need `InvoiceView` (approvers: non-draft invoices of their facilities); changes need `InvoiceManage`.
- PDF: `IInvoicePdfRenderer` (PDFsharp-MigraDoc 6.2.1) with its own `IFontResolver`; needs Arial, Liberation or DejaVu fonts installed.
- InMemory tests need a fake `IInvoiceNumberGenerator` (the real one uses SQL).

## Payroll batches

- `PayrollBatchBuilder.Build(start, end)`: Approved or Invoiced timesheets with `WeekStart` in the period and no batch yet (time lines at
  pay rates, all expenses as reimbursements), plus credit/debit adjustment lines (`LedgerDelta` over the pay rates) for timesheets
  already paid by an exported batch whose approved corrections are not yet paid.
- Lifecycle: Draft -> Exported. `Export` refuses a stale draft (signature compare), sets `timesheet.PayrollBatchId` (a timesheet is in at
  most one batch; adjustment lines do not move it), and records `ExportFileName`. There is no un-export.
- Generic CSV (`PayrollCsv`, columns in its XML doc): CRLF, UTF-8 with BOM, free text through `CsvFormat.Text` so a leading `= + - @` cannot run
  as a spreadsheet formula. No named provider layout: the owner has not named a provider.
- Reads need `PayrollView`; changes need `PayrollManage`. Gross amounts only.

## Permission gate for the API

`IPermissionChecker.RequireAny(permissions)` (not CQRS) backs the API's `[HasPermission]` filter: the caller's role is re-read from the database, 401 when there is no active account, 403 when no listed permission is held.
