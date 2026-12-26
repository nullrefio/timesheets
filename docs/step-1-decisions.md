# Step 1: decisions and findings

Written for PLAN.md step 1 ("Verify before writing code"). Date: 2026-10-24.

## D1-D12

All twelve are confirmed **as recommended in PLAN.md section 1** (confirmed by the owner in the
implementation session, 2026-10-24). Two refinements made while writing `docs/pay-rules.md`:

| # | Refinement |
|---|---|
| D6 | A `DoubleTime` rate type is added (the California rule produces double-time hours; the plan's list had no rate for them). Missing `DoubleTime` defaults to 2.0 x Regular, missing `Overtime` to 1.5 x Regular. |
| D7 | A correction is a new `shift_entry` whose `adjusts_entry_id` points at the entry it replaces, with `is_void` for a pure removal. |

## PDF library (PLAN.md section 0 candidate list)

Neither candidate is used.

| Candidate | Finding |
|---|---|
| `C:\code\pdf-generator` | A `DataScan.*` package set (`DataScan.PdfGenerator`, `DataScan.PdfServiceProxy`, `DataScan.Common.Steeltoe.Management`) wrapping Aspose. The standard says a Nullref platform never references a `DataScan.*` package. |
| `C:\code\pdf-render` | A net5.0 scratch console app that calls Aspose directly and loads a license file from `pdf-generator`. Not a library, and it needs a commercial license key. |

**Chosen:** `PDFsharp` + `MigraDoc` (MIT licence, no key, pure managed, runs on Linux), behind an
`IInvoicePdfRenderer` seam in `Services.Core`, so the library can be swapped. Added at step 10.
*This departs from the plan's two-candidate list and is flagged for the owner.*

## Payroll layout (D10)

The generic CSV ships first (columns documented in `Features/PayrollBatch`). **No named provider
layout is chosen.** Nothing in `C:\code` names a payroll provider (HireHub's docs say payroll is
"export or integrate instead"), and a provider layout invented without the provider's import spec
would be fiction. Needs the owner to name the provider; recorded as a gap in `AGENTS.md`.

## Where an assignment starts (D4, phase 4)

| Source | What marks a placement and its dates |
|---|---|
| HireHub (`C:\code\HireHub`) | `Assignment` (tenant entity): `TicketId` (unique), `CandidateId`, `JobId`, `FacilityId`/`Facility`, `Shift`, `StartDate`, `EndDate` (last day worked, inclusive), `Status` (stored only for `EndedEarly`/`Cancelled`; otherwise derived from the dates), `PayRate`, `BillRate`, `RatePeriod` (rates visible only with `ViewRates`). Created when a ticket enters a Hired-kind stage. HireHub's Integration API has an `AssignmentController`. |
| Recruiting system | A `JobApplication` at status `Hired` plus its accepted `Offer` (`StartDate`, `DurationWeeks`, `CompValue`, `CompUnit`, `Terms`). The `Job` also carries `StartDate`/`EndDate`. |

Phase 4 step 17 imports from these two. The import creates a *draft* assignment; staff complete
the rate card and overtime rule.
