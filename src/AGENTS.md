# AGENTS.md

## What this is

`src/` holds **Nullref.Timesheets**: time capture, approval, invoicing and payroll export for
running locums and travel assignments. A proof of concept, not a live
service. It **calculates gross hours and amounts only**; tax, withholding and payment belong to the
payroll provider and accounting system.

**The governing reference** is `C:\code\standards.md` (the platform standard). The build plan is
[`../PLAN.md`](../PLAN.md); the pay rules the calculation engine implements are
[`../docs/pay-rules.md`](../docs/pay-rules.md); step 1's decisions are in
[`../docs/step-1-decisions.md`](../docs/step-1-decisions.md). Anything that differs from the
standard and is not listed under *Deliberate deviations* below is a mistake: fix it or record it.

> Never import a `DataScan.*` package. Every one has a `Nullref.*` equivalent.

## Projects

| Project | Role |
|---|---|
| `Nullref.Timesheets.Domain.Types` | No dependencies. Every `…Constants` enum (all start at `Unknown = 0`), `PermissionConstants` and `DatabaseConstantValues`. |
| `Nullref.Timesheets.Infrastructure` | Cross-cutting, no EF: `PasswordHasher`, `PasswordPolicy`, `SecureToken`, `JwtSettings`, `ApprovalLinkSettings`, `RolePermissions`, `MoneyRounding`, `FacilityCalendar` (week and time-zone arithmetic), `PayEngine/PayCalculator` (the pay rules), `CsvFormat` (CSV escaping and formula-injection guard), `AutoTrim`, `Validate()`, `StandardConfig`. |
| `Nullref.Timesheets.DataStorage` | Entities (`Entity/`), configurations (`Configuration/`), `DataContext`, `UseTimesheetsNpgsql`. Schema in [`SCHEMA.md`](Nullref.Timesheets.DataStorage/SCHEMA.md). |
| `Nullref.Timesheets.DataStorage.Services.Core` | `ServiceBase` / `IServiceConfiguration` (first ctor arg of every service), caller helpers (`GetCaller`, `RequirePermission`, `GetCallerClinicianId`, `GetCallerFacilityIds`), `Features/<Feature>/{Models,Services,Utilities}`. Features: Auth, User, Clinician, Facility, Assignment, RateCard, Timesheet, ShiftEntry, Expense, PayCalculation, Approval (decide, plus `POST timesheet/{id}/approval/remind`: staff re-send the approvers' links, at most one per day per timesheet), Correction, Notification (stored messages, templates, senders, dispatch job, inbox and settings endpoints), Invoice, PayrollBatch (list models carry hours, line count and the W-2 / 1099 split), Report (read-only roll-ups for the staff overview: `GET report/summary?weeks=12`, bill and pay figures null without `BillRateView` / `PayRateView`). |
| `Nullref.Timesheets.WebsiteApi` (+ `.Tests`) | REST API: controllers (MediatR only), `[HasPermission]`, exception and user-context middleware, rate limiting, Swagger, the recurring-job host. See its `AGENTS.md`. |
| `Nullref.Timesheets.Infrastructure.Tests` | Pay engine worked examples 1-17 (`docs/pay-rules.md`), `LedgerDelta`, calendar, CSV, token, password and permission tests. Pure; no database. |
| `Nullref.Timesheets.DataStorage.Services.Core.Tests` | The real service graph over a fresh InMemory database (`ServiceHarness`, `Scenario`): approval, approval links, invoices, payroll, `CronSchedule`. |
| `Nullref.Timesheets.WebsiteApi.ValidatorTests` | Plain-reflection convention tests over controllers, models and services (no FluentReflection in the feed). |
| `Nullref.Timesheets.MockData` (+ `.TestHarness`, `.Tests`) | Seeded demo data generated through the real services; the console runner; tests for the generated shape. See its `AGENTS.md`. |
| `Nullref.Timesheets.Website` | npm project (React 18, Vite, TypeScript): clinician week entry, approvals, public approve-by-link, staff pages. Types are generated from the API's `openapi.json`. See its `AGENTS.md`. |
| `Nullref.Timesheets.Integrations.Hirehub` (+ `.Tests`) | Placement import: the create endpoint's service lives in `Services.Core/Features/PlacementImport`; this project polls HireHub's change feed and applies extensions and cancellations. See its `AGENTS.md`. |
| `Nullref.Timesheets.Integrations.Geolocation` (+ `.Tests`) | ZIP-code lookup behind the clock-in geofence (step 34). See its `AGENTS.md`. |
| `Nullref.Timesheets.Integrations.Ai` (+ `.Tests`) | The Claude reader for paper-timesheet scans (step 35); registered only when `Ai__ApiKey` is set. See its `AGENTS.md`. |
| `Nullref.Timesheets.DataStorage.Migrations` | `DataMigrationContext`, the design-time factory, `InitialCreate`, and the runner (`Program`). |

Beside `src/`: `../deploy/` (Dockerfiles, nginx, compose, `publish.bat`; deployed once, 2026-10-26), `../documentation/index.html` (non-technical feature tour) and `../documentation/tech-docs/` (technical pages, built by `_src/build.py`).

Dependency order: Domain.Types ← Infrastructure (← Infrastructure.Tests) ← DataStorage ← (Migrations, Services.Core (← Services.Core.Tests) ← (Integrations.Hirehub, Integrations.Geolocation, Integrations.Ai (each ← .Tests)) ← WebsiteApi ← (WebsiteApi.Tests, WebsiteApi.ValidatorTests)).

## Commands

```
dotnet build Nullref.Timesheets.slnx
dotnet test Nullref.Timesheets.slnx
dotnet run --project Nullref.Timesheets.DataStorage.Migrations      # apply migrations (set ConnectionStrings__Default)
```

Adding a migration, from inside `Nullref.Timesheets.DataStorage.Migrations`, naming the context:

```
dotnet ef migrations add <PascalName> -p . -s . --context DataMigrationContext
```

then the risk-gauge workflow (copy `[DbContext]`/`[Migration]` from the `.Designer.cs` onto the
migration class, delete the Designer, file-scoped namespace, `#nullable disable`, commit the snapshot).

Local database name: `timesheets` (`Host=localhost;Database=timesheets;Username=postgres;Password=postgres`).
Local settings live in a gitignored `appsettings.development.json` beside `appsettings.json` in `WebsiteApi` (connection string, a dev JWT signing key, the website base URL) and in `DataStorage.Migrations` (connection string). Create them on a new machine; the API loads the file when `ASPNETCORE_ENVIRONMENT=Development`, the migration runner in Debug builds.
Ports: API `6280`, website `5724`.
Website: `cd Nullref.Timesheets.Website && npm install && npm run verify`.

## Conventions

- Physical names are snake_case; lazy loading is off; every navigation needs an explicit `Include`.
- Enums are `…Constants` in `Domain.Types`, int-backed, explicit values, `Unknown = 0`, only appended.
- Entity dates that are calendar dates (assignment dates, week start, effective dates, holidays,
  invoice period) are `DateOnly`; instants are UTC `DateTime`. Models use NodaTime (`LocalDate`, `LocalDateTime`).
- Money and rates are `decimal` in `numeric(12,2)`, USD only; hours stay `numeric(18,4)`. Rounding is
  half away from zero at line level (`MoneyRounding`).
- A shift is filed under the week and local day of its **start** in the facility's time zone.

## Deliberate deviations from standards.md (do not fix these back)

1. **Unique indexes are declared fluently** (`HasIndex(...).IsUnique()` in the configuration) while the
   matching `[Indexed]` stays for name and column order: `IndexedAttribute(isUnique: true)` in
   `Nullref.EFCore.Extensions` 2026.922.700 builds a non-unique index.
2. **Money columns are re-typed after `base.OnModelCreating`** in `DataContext`: the base applies its own
   column-type conventions last and ignores `[Column(TypeName = …)]`.
3. **`DateOnly` on entities for calendar dates** (standards §3 says `DateTime`); HireHub does the same.
4. **Invoice numbers come from `invoice_number_counter`, not a PostgreSQL sequence.** PLAN.md D9 says
   "a database sequence", but a sequence skips numbers when the issuing transaction rolls back, which
   contradicts "gap-free". The counter row is incremented under a row lock inside the issuing transaction.
5. **No FluentReflection and no `[HasPermission]` package exist** in the local feed; the permission
   attribute is local to WebsiteApi and the convention tests use plain reflection (when those steps land).
6. **No `Hangfire` / `BaseTask`**: recurring work is plain `RecurringJobs/` classes driven by `RecurringJobHostedService` in the API (a minute tick and a small cron reader, `CronSchedule`).
7. **The API uses the default `WebApplication` configuration chain**, not `StandardConfig` (which the migration runner uses), so `WebApplicationFactory` settings and `ASPNETCORE_ENVIRONMENT` files behave normally. Secrets are still empty in `appsettings.json` and come from environment variables.
8. **No `IServiceInstaller` classes in the API**: the host's registrations are grouped as `Add…` extension methods in `WebsiteApi/Startup/`, and business services use `InstallServicesAllAssemblies`.
9. **Test package versions follow `Nullref.Common.Testing`** (it requires Mvc.Testing 10.0.9, Test.Sdk 18.6.0, Moq 4.20.72), which is newer than the rest of the ASP.NET 10.0.5 set.

## Known gaps / verification status

- 2026-12-27: `Nullref.*` packages restore from the public feed `https://nuget.nullref.io` (no local folder). Moved to Common and EFCore.Extensions 2026.1227.1929, CommandQueryGenerator 2026.1227.2027, Geolocation client 2026.1227.2106 (needs NodaTime 3.3.7); `dotnet build` and `dotnet test` pass. The page-size cap below was not rechecked against the new `ModelBases`. Restore reports known vulnerabilities (NU1902/NU1903) in AngleSharp, HtmlSanitizer, MailKit, MimeKit, Newtonsoft.Json, SwaggerUI, Pkcs and Bcl.Cryptography; the previous versions reported the same list. Not yet addressed.
- 2026-12-26, Windows (SDK 11.0.100): `dotnet test` and `npm run verify` pass. `Nullref.Common.ModelBases` 2026.1102.2005 puts no upper bound on `PagingCriteriaModel.PageSize`, so `ValidatableObjectExtensions.Validate` rejects anything over `MaxPageSize` (100); a paged query must call `Validate()`.

- Tests (step 13): the InMemory provider does not enforce relational constraints, row locks or transactions, so the invoice-number
  counter's locking, unique indexes and the issue transaction are **not** exercised; `ServiceHarness` ignores the InMemory
  transaction warning. Expect to run the same flows once against PostgreSQL.
- Nullable `RateType` on `InvoiceLine` / `PayrollBatchLine` carries no `[EnumConstraint]`: the attribute rejects null, which broke every draft that contained an expense line (found by the mock data run).
- Website (step 15): `npm run verify` passes (typecheck, lint, format, 28 unit tests, build); 8 mocked Playwright flows pass in Chromium; the live-API Playwright flow has never been run.
- Placement import (step 17): the create endpoint, import service and HireHub poll are built and tested (InMemory, stubbed HTTP). **Nothing in the recruiting platforms calls the create endpoint yet** (outside the read-only access granted), and the poll has never met a live HireHub. See `Nullref.Timesheets.Integrations.Hirehub/AGENTS.md`.
- Built with .NET SDK 10.0.402 in a Linux container; `dotnet build` of the projects above passes.
  **Verification status (2026-10-27):** `deploy.bat` has run on Windows, producing a completed deploy to timesheets.cc on 2026-10-26
  (`deploy-run.log`: images built, PostgreSQL healthy, `migrate` container ran and exited, `ts-api` started), so `InitialCreate` has been applied to PostgreSQL
  on the Lightsail host. Not verified from this repo: the demo-data load (`rebuild-db.bat`) result, any request against the live API, and the
  live-API Playwright flow. Tests still run on the InMemory provider only (see the first bullet), and solution builds and tests were last run on Linux (SDK 10.0.402).
- Overtime rules (step 36): `Infrastructure/PayEngine/OvertimeRuleDefinition` + `OvertimeRules` hold one definition per preset (None, Weekly40, CaliforniaDaily with its weekly 40,
  AlaskaDaily, ColoradoDaily with consecutive hours, NevadaDaily, EightEighty); `PayCalculator` classifies each regular minute once (daily bands, then consecutive run, then the weekly or
  14-day threshold on what is still regular). `GET /overtime-rule` is the public catalog (thresholds and a worked example run through the engine) and feeds the Pay rules page;
  `GET /overtime-rule/default?state=` gives a state's default. `state_overtime_default` rows override the built-in defaults; `overtime_wage_setting` rows override the built-in
  Nevada minimum wage ($12.00 from 2024-07-01). Every assignment rule change needs `OvertimeRuleReason` and writes an `assignment_rule_change` row (`GET assignment/{id}/overtime-history`);
  a rule change reaches a timesheet at approval or through a correction, never retroactively. 8/80 needs `assignment.period_anchor_date` (first day of a facility week, fixed once timesheets exist).
  Judgement calls and ambiguities are in `docs/pay-rules.md` section 8.
  - Stipends (step 37): `MealsStipend`, `HousingStipend`, `PerDiem` rate lines carry `rate_line.stipend_unit` (Day or Week); the engine writes unit-based lines (`PayCalculator.IsUnitBased`),
  prorates weekly units by the assignment's days in a partial first or last week, and `PayrollBatchLine.NonTaxable` / the CSV `non_taxable` column mark them. `gsa_per_diem` holds the GSA maximums;
  `GsaLimits` answers from a table row, else the FY2026 snapshot in `GsaSnapshot` (the 10 core demo cities, Phoenix from a published mirror) and else the standard rate ($110 / $68).
  `GsaRefreshJob` (Mondays 04:30 UTC) calls `GsaClient` (`x-api-key` header) only when `Gsa__ApiKey` is set; `GET /gsa-per-diem?assignmentId=&date=` feeds the rate card editor's hint and warning.
  // TODO(next-phase): configure `Gsa__ApiKey` (api.data.gov) on every environment that demos live maximums; the snapshot covers only the core demo cities and FY2026.
  // TODO(next-phase): tax-home eligibility is not checked; stipends are paid and flagged non-taxable as the rate card says (docs/pay-rules.md section 8).
  // TODO(next-phase): no screen edits `state_overtime_default` or `overtime_wage_setting`; change them in the database.
  // TODO(next-phase): the Alaska hospital exemption and the Nevada 4 x 10 agreement are not tracked per employee; staff pick `Weekly40` for those assignments.
- Anomaly flags (step 40): `TimesheetAnomalyDetector` (`Infrastructure/Anomaly`, pure) returns `AnomalyFlag`s (kind, severity, fingerprint, message) for a week; limits are constants in that file (16h shift, 8h rest, 6h break threshold, 20% over template).
  `ITimesheetFlagger.Refresh(timesheetId)` (`Features/Flag/Utilities`) loads the inputs, runs it and syncs `timesheet_flag` by fingerprint (acknowledgements survive while the situation remains). It runs after Submit and at the end of
  `PayCalculationService.CalculateTimesheet`. `FlagService` lists (clinicians get 403) and acknowledges (`TimesheetApprove`, idempotent). `TimesheetListModel.OpenFlagCount/TopFlagSeverity` and the `Flagged` filter come from `FlagList`.
  Flags never block submit or approval.
  // TODO(next-phase): thresholds are fixed in code, not per facility; the fence check uses the stored punch location result and does not re-evaluate.
- Payroll layouts (step 41): `IPayrollExportLayout` (`Features/PayrollBatch/Layouts`) is a pure function of `PayrollExportContext` returning a `PayrollExportTable` (rows as written, `Problems`, `Warnings`); `PayrollExportLayouts.All` registers `Generic` (the original CSV), `AdpWorkforceNow` (W-2, `PR{co}EPI.csv`) and `ContractorPayments` (1099, QuickBooks bill import).
  `PayrollBatchService.GetPreview/GetCsv/Export` take an optional `layout` (query string); Export builds the table first and refuses with the named problems before it locks anything. Settings: `payroll_export_setting` (company code, batch prefix, bill accounts; the demo seed sets `NRF`/`TS`) and `payroll_code_map`
  (overrides of `PayrollExportDefaults`); `clinician.payroll_file_number` is unique when set. Spec and what is unverified: `docs/payroll-layouts.md`. The website has `PayrollExportDialog` and `/settings/payroll`.
  // TODO(next-phase): ADP's column limits, the Batch ID length and whether ADP adds rows that share a file number are from public vendor guides, not a customer's ADP template; verify with the first real import.
  // TODO(next-phase): the contractor file writes only the QuickBooks bill columns above; no terms, location, tax code or class.
  // TODO(next-phase): ADP pays hours at the employee's rate in ADP unless `Temp Rate` is written; a batch with several regular rates leaves it blank.
- Approver tools (step 39): `ApproverScope` (`Features/Approval/Utilities`) answers who may decide a facility's timesheets: active `facility_approver` links plus an `approver_delegation` window (both end days
  inclusive, UTC date; null facility means all the approver's facilities). `ServiceBase.GetCallerFacilityIds`, the emailed-link check, `ApprovalRequester` and the text reply all use it. `DelegationService` (Approver role only,
  max 90 days, no overlap) backs `/delegation`; the profile page shows it as "Out of office". `facility_approver.is_backup`: `ApprovalRequester` asks primaries (and stand-ins) first, backups once the timesheet has waited
  `ApprovalLinkSettings.BackupAfterDays` (4) and on every reminder after that; a facility with no primary asks the backups. `ApprovalReminderJob.Escalate` sends `ApprovalEscalated` once per timesheet to every active
  account manager after `EscalateAfterDays` (6). `ApprovalService.ApproveMany` (`POST approval/approve-many`) runs the normal approve per timesheet and clears the change tracker after a failure.
  Approve by text: `POST integration/twilio/inbound` (anonymous, Twilio-signature checked against `Twilio__InboundUrl` or the request URL, 404 when unsigned) calls `ApprovalTextReplier`; only an exact YES from an active, opted-in
  approver's number, at a facility with `sms_reply_approval` and no `approver_attestation`, with exactly one open request, approves; two or more open requests approve nothing and reply with the approvals link; anything else gets no reply.
  Website: `/approvals` checkboxes and "Approve selected", `OutOfOffice` card on `/settings/profile`, `/settings/approvals` (backup toggle and the text-reply switch per facility).
  // TODO(next-phase): configure `Twilio__InboundUrl` and point the Twilio number's incoming-message webhook at `/api/v1/integration/twilio/inbound`; the approval text is only a reply path once that is done.
  // TODO(next-phase): a delegate is not notified when someone hands over to them (they are asked about each timesheet); delegation dates use the UTC date, not the facility's time zone.
  // TODO(next-phase): the approval event of a text approval is recorded as `via_approval_link` (the text is the private channel); there is no separate "via text" marker.
- Credentials (step 38): `credential_type`, `clinician_credential` (dates, document, verification) and `credential_requirement` (facility defaults plus per-assignment additions, unioned).
  `Features/Credential/Utilities/CredentialRules.Gaps` is the one pure rule: a required type is covered on a worked day by a credential issued on or before it and not expired, and for a
  state-licence type only one for the facility's state counts; it reports the first uncovered day per type (Missing or Expired). `CredentialChecks.Gaps` feeds it from the database and is used
  by `TimesheetService.Submit` (blocks with a 422 under `CredentialIssues` when `facility.credential_gate` is `Block` and no `CredentialOverride` approval event exists for the timesheet) and by
  `TimesheetModel.credentialIssues`. Staff with `CredentialOverride` (Admin, AccountManager) clear one timesheet with a reason (`POST credential/override/{timesheetId}`, `approval_event` type 9).
  A clinician adds and renews their own credentials (unverified until staff with `ClinicianManage` mark the document checked; a clinician's change to what was verified clears it).
  `CredentialExpiryJob` (13:00 UTC daily) sends the `CredentialExpiring` kind at 30, 14 and 7 days (recorded in `clinician_credential.reminded_at`) and one summary to every active account manager.
  Website: `/credentials` (a clinician's own, or staff's expiring list and per-clinician view), `/settings/credentials` (types, facility requirements and gate, assignment requirements).
  // TODO(next-phase): there is no per-clinician account manager link, so the expiry summary goes to every active account manager.
  // TODO(next-phase): the credential document is stored in the database like receipts; move both to object storage together.
- Auth: tokens carry only user id, email and one role claim; permissions and facility scope are re-read from the
  database per request (`RolePermissions`, `FacilityApprover`). Step 29 added the `stamp` claim (`AppUser.SecurityStamp`), which `UserContextMiddleware`
  compares on every request: a mismatch or missing claim is 401, and the stamp changes on password, role or active change.
- Account lifecycle (step 29): a user is Invited (empty `PasswordHash`), Active, Locked or Deactivated; status is derived, never stored. `user_token` holds
  Invite (7 days), PasswordReset (60 min) and SignInLink (15 min, clinicians and approvers only) tokens: hash only, a 12-char short code for texts, single use,
  a newer token of the same purpose retires older ones. Five failed logins lock the account 15 minutes (`AccountSecurity`) and send an alert; at most 3 recovery
  messages per person per hour; the anonymous recovery endpoints answer identically for unknown addresses and are rate limited (`RecoveryPolicy`).
  `PathRedactor` and `deploy/nginx.conf` redact the token paths in logs. Mock data seeds two invited users and a locked viewer (locked for 7 days so the demo keeps an example).
- Paging (step 30): the lists that can grow (timesheets, invoices, payroll batches, messages, users) take a `*QueryModel : PagingCriteriaModel` and return
  `PaginatedResponseModel<T>`: page size 25 by default and 100 at most (`PagingRules`, which the query models call from `Validate`), a `[Sortable]` response
  model, the default order set with `IsDefault`, and `AppendLast` on the id so pages never repeat a row. `Order` is `field` or `field,desc` (camelCase names),
  `Search` is every word matched against the listed columns. Facilities, assignments and rate cards stay plain lists (tens of rows).
  `GET /timesheet/board` gives the five status columns with their counts, paid minutes and bill total (one `GROUP BY`) and the first 25 cards of each; further cards
  come from `GET /timesheet?Status=X&PageNumber=n`.
- Week grid (step 31): `POST /timesheet/{id}/entries/bulk` (`SaveShiftEntriesModel`: `Add`, `Update`, `DeleteIds`, at most 100 rows) is all or nothing and names the failing row in the 422 (`Add[2].Start`);
  `POST /timesheet/{id}/copy-previous` copies last week's effective shifts +7 days by the wall clock with notes cleared and lists the rows it skipped. `shift_template` (per assignment, at most 12)
  holds the patterns; `ShiftTextParser` seeds one from a placement's optional `ShiftText` when it is unambiguous. `GET /timesheet/{id}` also returns `defaultBreakMinutes` (the facility's) and `lastShift`.
  // TODO(next-phase): HireHub's change feed carries no shift text, so only the integration endpoint seeds patterns; staff and clinicians add the rest.
- Stored totals: `timesheet.paid_minutes`, `timesheet.bill_total` and `invoice.total` are written by `DerivedTotals.ApplyAsync`, which `DataContext.SaveChangesAsync`
  calls before every save (the synchronous `SaveChanges` does not, nothing in the app uses it). It recomputes from the tracked, added and stored rows for each
  timesheet or invoice touched, so sorting and summing a list never loads entries. `PagingTests` compare the stored values with a fresh calculation. Any new code that
  changes shift entries, calculated lines or invoice lines must go through `SaveChangesAsync`.
- Text search: every string column uses the nondeterministic collation `ci_collation`, which PostgreSQL will not use with `LIKE` or regular expressions. Use
  `WhereContainsCi` (`DbExtensions`): on PostgreSQL it collates the column to `"C"` and uses `ILIKE`, on the in-memory provider it lowercases. The same applies to
  any SQL written in a migration: `regexp_replace` and `~` need `COLLATE "C"` on the column.
- Migrations are checked on real PostgreSQL, not only in memory: the in-memory provider ignores collations, missing tables and SQL in migrations. Steps 28-30 were
  squashed into `Steps28To30` after the step 28 migration was found to alter a table that no migration created. When you add a migration, apply the whole chain to an
  empty PostgreSQL and run the mock-data harness against it (`Nullref.Timesheets.MockData.TestHarness --connection ...`).
- Rate-card overlap is checked in the service (same assignment, overlapping dates, shared rate type); there is no
  database exclusion constraint.
- Notifications (step 28): every message is stored in `notification_message` and shows in the recipient's inbox. `Notification:Mode` is `Capture`
  by default (nothing leaves the app) and `Live` hands messages to `SmtpEmailSender` (MailKit; SES is the intended host) and `TwilioSmsSender`
  through `NotificationDispatchJob` (every minute, retry with backoff). Suppressed domains (`example.test`) and an unconfigured provider leave the row
  `Stored`. **Never run against a live SES account or Twilio number from this repo:** the senders have been exercised only against fakes. Texts need a
  number, a stored opt-in and the consent wording; account-security kinds always go by email. `// TODO(next-phase): A2P 10DLC brand and
  campaign registration is needed before live US texts.` The Twilio status callback (`POST /api/v1/integration/twilio/status`) checks the
  `X-Twilio-Signature` header against the configured URL and auth token.
- Recurring jobs have no scheduler package; the API host runs them from a hosted service (one instance only, no leader election). Settings
  classes are registered by the API's `AddTimesheetsSettings`.
- Rate limits are per client address and in memory (one API instance). Behind a proxy the API trusts `X-Forwarded-For`, so the proxy must be the only way in.
- Invoice PDFs use PDFsharp-MigraDoc (not one of the plan's two candidates; chosen because it needs no native binaries). It has no font fallback on Linux: `InvoicePdfRenderer` ships a font resolver (Arial on Windows, Liberation/DejaVu on Linux), so the deployment image must include one of those fonts. Rendered once in a Linux container; never on Windows.
- Invoice settings (`InvoiceSettings`: agency name, address lines, remit-to) come from the `Invoice` configuration section.
- Expense corrections and mileage (step 32): a mileage expense sends miles, from and to; the server prices it (`ExpenseRules.Price`, `MileageRates.Resolve`: the clinician is paid the assignment rate else the default, the facility is billed its rate else the default; `GET timesheet/{id}/expense/mileage-quote/{date}` previews the rate).
  `expense.amount` is now `pay_amount`; `bill_amount` is what invoices use. Facility markup and per-type caps / receipt threshold live on `facility.expense_markup_percent` and `expense_policy` (`GET/PUT facility/{id}/expense-rule`, `FacilityManage`); mileage rates on `mileage_rate` (`mileage-rate`, `RateCardManage`).
  Submit refuses a missing receipt on the field `Expenses.<id>`. After approval an expense is changed with a correction row (`timesheet/{id}/expense-correction`: request, void, withdraw, approve, reject); `DerivedTotals.EffectiveExpenses` picks the live version and invoices and payroll post credit / debit adjustment lines for changes after invoicing or payment.
  // TODO(next-phase): the fallback IRS rate schedule in `MileageRates.IrsCents` covers 2024-2026 only; a new year needs a default `mileage_rate` row added by staff.
- Attestation (step 33): `POST timesheet/{id}/submit` takes `SubmitTimesheetModel` (`certified` must be true, `fullName` must match the caller's profile name or clinician name, ignoring case and spacing) and writes a `timesheet_attestation` row with the exact statement text, IP and user agent (`UserContextModel.UserAgent`, set by `UserContextMiddleware`).
  Approve (`timesheet/{id}/approval/approve` and `approval-link/{token}/approve`) takes `ApproveTimesheetModel`; `facility.approver_attestation` makes the typed name mandatory, otherwise the approval is recorded under the account name. A rejection is not signed. `TimesheetListModel.ApproverAttestationRequired` tells screens to ask; board drags refuse when it is set.
  `GET timesheet/{id}/attestation` lists signatures. `GET timesheet/{id}/pdf` and `GET invoice/{id}/backup-pdf` return the timesheet backup PDF (`TimesheetBackupBuilder` + `TimesheetBackupPdfRenderer`; no rates, bill amounts only for callers with `BillRateView`). The dispatcher attaches the invoice backup to the `InvoiceIssued` email (`IEmailSender.Send` takes attachments; `ITimesheetBackupAttachments`).
  // TODO(next-phase): the invoice PDF itself is not yet attached to that email; only the timesheet backup is.
- Time clock (step 34): `ClockService` (`GET clock`, `POST clock/punch`, `DELETE clock`, `GET clock/timesheet/{id}`) records `clock_punch` rows (ClockIn, BreakStart, BreakEnd, ClockOut). One open session per clinician (the newest clock-in or clock-out decides); clock out builds the shift through `ShiftEntryRules.Resolve` + `ThrowIfOverlap`, updates the unclaimed row starting within `MatchWindowMinutes` (60) of the clock-in instead of adding one, takes the summed breaks as the unpaid break, and writes nothing when anything refuses. A submitted week, a session over 24 hours (use `DELETE clock`) and one under a minute are refused.
  Each punch stores the browser's position and `ClockRules.Locate` against `facility.latitude/longitude/geofence_meters` (default 300): Inside, Outside (kept, `OutsideFence` true for the approver), NotShared, NoGeofence. Facility coordinates come from the facility API, or `FacilityGeocoder` fills them from the ZIP code through an `IZipCoordinateLookup` (`Integrations.Geolocation`, `Geolocation__*` settings; none registered means no lookup). `ClockReminderJob` (every 15 minutes) sends `ClockInReminder` once per open session over 14 hours or per template-assignment shift that started 30 minutes ago with no clock-in; it is a text only for clinicians who agreed to texts.
  // TODO(next-phase): the website has no facility editor, so coordinates and the fence radius are set through `PUT facility/{id}` or the ZIP lookup; a settings page for them belongs with the facility screens.
  // TODO(next-phase): `ClockReminderJob` has no per-clinician quiet hours; a night-shift clinician is reminded at any hour.
- Paper timesheet upload (step 35): `TimesheetDocumentService` (`GET timesheet/{id}/document`, `POST` multipart, `GET .../{documentId}` download, `DELETE .../{documentId}`) stores the facility's scan as `timesheet_document` (PDF, JPEG, PNG or HEIC by the file's own bytes, up to 10 MB, at most 10 per timesheet, added and removed only while the week is editable; every role that can see the week can list and download). Reading is done by `IDocumentExtractor`; `Integrations.Ai` registers the Claude implementation only when `Ai__ApiKey` is set, and the service takes `IEnumerable<IDocumentExtractor>`, so no registration means status `NotAttempted`. HEIC and images over 5 MB are `Unsupported`; any reader exception or answer that fails `DocumentExtraction.Parse` is `Failed`; neither ever fails the upload. A good answer is stored as suggestions only: the website puts them in the grid as unsaved, highlighted rows (`lib/weekGrid.applySuggestions`), never over a day that already has hours, and nothing is a shift until Save week. nginx `client_max_body_size` is 11m.
  // TODO(next-phase): configure `Ai__ApiKey` on every environment that demos this; without it the scan is stored and the clinician types the hours beside it, and the demo seed's scans are stored unread.
  // TODO(next-phase): HEIC photos are not sent to the reader (the Messages API does not take them); converting them to JPEG on upload would let them be read.
- Overview additions (step 43): `ReportService.GetSummary` calls `ReportInsights.Fill` (`Features/Report/Utilities`), which fills margin (needs bill and pay rights), cash forecast, DSO and revenue at risk (need the bill right), cycle time, overtime exposure and leaks, runway, expiring credentials (clinician right) and flags; sections the caller cannot see stay null. `ReportMath` is pure; `TimesheetEstimator` values unapproved paid time at the regular rate card (a floor, reusable for step 46). `assignment.account_manager_user_id` (AccountManager or Admin only, `GET assignment/account-managers`); the board filters by it. Website: `OverviewCards`, `lib/overview.ts`, `lib/assignments.ts` (`assignmentBody` keeps the account manager on every PUT).
  // TODO(next-phase): revenue at risk and the cash forecast value unapproved time at the regular rate because the pay engine only runs at approval; no HireHub extension status is stored, so runway shows only the import source and reference.
  // TODO(next-phase): the cash forecast assumes an invoice run 7 days after approval and approval 14 days after submission; the risk thresholds (2 days, 30 days) are constants in `ReportInsights`.
- Audit trail (step 44): `AuditView` (Admin, Billing, Viewer). `audit_event` (`AuditEvent`) records the changes with no history table of their own; services call `RecordAudit(actor, kind, entityId, action, summary, changes, assignmentId)` (`ServiceBase`, `Features/Audit/Utilities/AuditRecorder.cs`) before their own `SaveChangesAsync`, so a refused change leaves no entry. `AuditChange.Diff` compares two snapshots (`AuditSnapshot.Of` reads an entity's simple columns; `AuditText` words dates, amounts and enums). Hooked into rate cards, invoice issue/void/payment record/delete, payroll export, user admin, assignment and facility updates. `AuditService` (`GET audit`, `GET audit/export`) unions `approval_event`, `timesheet_attestation`, `assignment_rule_change`, provider-reported `invoice_payment` and `audit_event`, newest first, each source cut to the rows the page needs; `InvoiceService.GetLineSource` (`GET invoice/{id}/line/{lineId}/source`, `InvoiceLineSources`). Website: `/audit` (`pages/Audit.tsx`), `AuditPanel` on the timesheet, invoice and assignment pages, `LineSourceDialog` ("Where from?" on invoice lines). New entries: add a `RecordAudit` call beside the change and an `AuditActionConstants` member (append only).
  // TODO(next-phase): changes made outside the services (a direct database edit, a migration) are not in the trail; clinician profile, facility approver and holiday edits, credential edits and expense rule edits are not recorded yet.
  // TODO(next-phase): the trail reads each source separately, so a record with thousands of entries pages by re-reading the newest rows; a single indexed union view would make deep pages cheaper.
- Weekly digest (step 45): `WeeklyDigestJob` (hourly; acts at or after 07:00 Monday in `Invoice:TimeZoneId`, default America/Los_Angeles) queues one `WeeklyDigest` email per recipient, deduplicated by `notification_message` rows with `RelatedEntityType = "WeeklyDigest"` since that 07:00. Recipients: active staff roles (`DigestRoles`); Admin on by default, others only with a `notification_preference` row `EmailOn = true` (`NotificationDefaults.For(kind, role)` holds the role-aware default). `DigestBuilder` (`Features/Digest`) reads `IReportSummarySource.Summarize(weeks, role)` (implemented by `ReportService`, the same body as `GetSummary`), so figures follow the Overview and the caller's bill/pay visibility. The PDF (`DigestPdfRenderer`) is rendered by `NotificationDispatcher.AttachmentsFor` at send time through `IDigestAttachments`. `DigestService` (`GET digest`, `POST digest/send`) backs the card on `/settings/notifications` (`DigestCard`); `NotificationRequest.Requested` makes a one-off ignore the person's switch. No migration: the digest stores nothing of its own.
  // TODO(next-phase): the Monday run happens only if the job is up that Monday; a missed Monday is not sent late.
  // TODO(next-phase): the digest has no per-person choice of day or hour, and the margin lists are by facility only.
- Clinician earnings (step 46): `EarningsService.Get` (`GET earnings`, `PayRateView` plus a clinician id; staff and approvers are Forbidden) reads only the caller's timesheets. Approved/invoiced weeks use stored `calculated_line`; others use `IPayCalculationService.Project` (the engine without storing; null when a rate is missing, shown as no amount). `payroll_export_setting` gained `pay_frequency`/`pay_anchor_date` (`PaySchedule.Next`), edited on `/settings/payroll`. Website: `/earnings` (`pages/Earnings.tsx`), nav "My earnings". Gross only; never reads bill rates.
- Facility portal (step 47): `FacilityPortalService.Get` (`GET facility-portal?facilityId=`, new `FacilityPortalView` permission held by Approver and Admin). Approvers are scoped by `GetCallerFacilityIds`; an out-of-scope facility is 404. Bill amounts only. Spend is approved/invoiced timesheets bucketed by the Monday of week start + 3; units split a timesheet by paid minutes per shift unit ("No unit" when none). Credential standing is computed against facility and assignment requirements with a 30-day window and returns text only. Website: `/facility` (`pages/FacilityPortal.tsx`), nav "Facility home"; Home sends approvers there. Open invoices link to `/invoices/:id` for payment. No migration. `// TODO(next-phase)`: unit spend is an allocation by paid minutes, not a billed-per-unit figure; an approver cannot yet download an invoice PDF from the portal list itself.
- Marketing messages (step 48): `GET message-sample` is anonymous (`MessageSampleService.List`, `NotificationTemplates.Preview`/`NotificationTemplate.Preview` fill the real templates with `SampleData`; the story kinds are TimesheetReady, ApprovalRequested, TimesheetApproved, InvoiceIssued). Add a kind to `MessageSampleService.Story` to show it on the home page. Website: `Landing.tsx` (hero email + text, message story), `components/MessageMockups.tsx`, `components/RoiCalculator.tsx` with `lib/roi.ts` (visitor figures only, no defaults), `/login?demo=inbox` signs in as approver1 and lands on `/messages?open=approval`. The anonymous-endpoint count in `AnonymousEndpointsTests` is now 17. `// TODO(next-phase)`: the samples show `Your Agency Name`, not a per-agency brand; the Playwright specs for this step were written but not run in the build environment.
  // TODO(next-phase): the year to date counts approved weeks by the week's start date, not by pay date, and a week split across New Year lands in the earlier year.
  // TODO(next-phase): the pay schedule is one agency-wide setting; no holidays shift the pay date and there is no per-clinician schedule.
- Invoices that get paid (step 42): `Issue(id, IssueInvoiceModel)` emails the invoice PDF (plus the timesheet backup) to the facility's `facility_billing_contact` rows (main contact; cc contacts copied; others get their own mail) and asks `IPaymentLinkProvider` for a pay link (best effort; `invoice.payment_url`). `Send` re-emails. Payments are `invoice_payment` rows (`InvoicePayments.Apply` keeps `paid_amount` and Paid status; `Void` refused once paid_amount > 0; only Manual payments can be deleted). `POST integration/stripe/event` (anonymous, HMAC-SHA256 `Stripe-Signature`, 300 s tolerance, uniform 404, idempotent on `provider_payment_id`) records online payments. `InvoiceDueJob` (daily 15:00 UTC) sends reminders by `InvoiceReminderStages`; `AccountingSyncJob` (hourly :15) runs `IAccountingSyncRunner`. `GET invoice/accounting-export` writes the QuickBooks Online CSV or Desktop IIF (`AccountingFiles`). `Integrations.Payments` registers Stripe and QuickBooks Online only when configured. Website: Paid column, record payment, QuickBooks export card, `/settings/billing`.
  // TODO(next-phase): set `Stripe__SecretKey`, `Stripe__WebhookSecret` and the `QuickBooks__*` secrets, and point a Stripe webhook at `/api/v1/integration/stripe/event`; the adapters have only run against fake HTTP handlers.
  // TODO(next-phase): register the QuickBooks Online app; API sync is unverified against a live company, and the CSV and IIF files have not been imported into real QuickBooks.
  // TODO(next-phase): an overpayment is recorded in full; a payment for a void invoice is not recorded; Card versus ACH is inferred from the Stripe event type.
