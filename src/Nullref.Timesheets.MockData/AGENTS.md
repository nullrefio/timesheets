# AGENTS.md

**clears** the database and fills it afresh
facilities, a clinician enters time, the facility's approver approves, billing issues, payroll exports). Nothing is written to
the tables directly except user accounts, so calculated lines, invoice numbers and payroll lines are the engine's own.

- Scale: `MockDataOptions.Scale` is `Small` (the default, what the tests and charts are built on) or `Demo` (what `rebuild-db.bat` and the harness use unless `--scale small`):
  30 facilities in 19 states (WA, OR, AK, CO, NV, TX, NY, FL and more beside the original five), 140 clinicians (100 W-2, 40 1099), 180 assignments, 26 weeks (about
  3,600 timesheets), two-week invoice and payroll blocks (about 11 exported batches plus one draft, the older half of the invoices paid, some left overdue, a void one
  with its replacement). `ClinicianCount` overrides the clinician count for tests and quick runs (`--clinicians 12`). `Progress` prints the phase starts. The in-memory
  provider scans a whole table for every query, so the full Demo seed is only practical on PostgreSQL (several minutes); `DemoScaleTests` run the Demo shape with
  12 clinicians.
- Shape (Small): 10 facilities in 5 time zones (3 in California, one Arizona with no DST, Sunday-start weeks at four of them), 28 clinicians
  (20 W-2 hourly, 8 1099 physicians), 40 assignments, up to 12 past weeks of timesheets per assignment (about 340), shifts that cross
  midnight, holidays, on-call / call-back / flat-shift for physicians, expenses, a mid-assignment rate change on one assignment in five.
- Lifecycle: weeks 12-9 are approved, invoiced, **paid** and exported in payroll batch 1; three corrections follow (one approved, one
  rejected, one pending); weeks 8-5 are invoiced (**issued**, one **voided** and re-drafted) and exported in batch 2, which therefore carries the
  pay adjustment; weeks 4-3 are approved or submitted with one **draft** invoice; weeks 2-1 are draft, submitted or rejected.
- Dates are relative to the clock's today. The only randomness is `new Random(MockDataOptions.Seed)`; the same seed on the same day gives
  the same totals (ids differ).
- Every account uses `MockDataGenerator.DemoPassword` (`Demo-pass-2026`). `admin@`, `billing@`, `payroll@`, `approver1..10@`,
  and `<first>.<last>@example.test` for clinicians. Nothing here is a real organisation or person.
- Every run first **clears all data** (`TRUNCATE ... RESTART IDENTITY CASCADE` on every table except the migrations history; the in-memory provider is deleted and recreated), then generates fresh mock data. It always resets the database, so never point it at data you want to keep.
- `MockDataHost.Build(...)` is the service graph (same `InstallServicesAllAssemblies` as the API) over the database the caller picks.
- PostgreSQL: the harness has been run against PostgreSQL 18 (embedded binaries in the build VM) at `Small` and at `Demo` with 12 clinicians. The full `Demo` seed (140 clinicians) has not been run end to end; it takes several minutes and prints progress.
- Every assignment gets shift patterns (W-2: "Days 7a-7p" and "Nights 7p-7a"; physicians: "Clinic 8a-5p"), and every third facility has a 45-minute default break (the rest 30), so the week grid has chips to show.
- Mileage expenses carry miles, from and to and are priced from the mileage-rate table; lodging gets a generated receipt PNG (`MockReceiptImage`), so the demo timesheets pass the receipt rule. One approved and one pending expense correction are seeded in the first block.
- Every submit carries the clinician's typed name; every second facility has `ApproverAttestation` on, and its approvals carry the approver's typed name, so the demo data has both kinds of signature.
- Every facility has coordinates (`MockDataCatalog.CoordinatesOf`) and a 300 or 500 meter fence. Recent weeks of about two in five assignments carry clock punches written straight into the table (`AddClockPunches`): mostly inside the fence, about one in twenty outside it and one in ten with no location.
- A few recent weeks (`k <= 2`, about one assignment week in six) carry a photo of the facility's paper timesheet, added through `TimesheetDocumentService` (a receipt-style PNG named `facility-timesheet.png`). The seed has no reader, so each is stored `NotAttempted`.
