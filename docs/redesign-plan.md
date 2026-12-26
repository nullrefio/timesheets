# Website redesign: implementation plan

The production site (timesheets.cc) works but looks like a plain form app: a top bar, one card per
page, plain tables. This plan turns it into a staff workspace with a sidebar, a dashboard with
charts, a kanban timesheets board, and a stronger public landing page. It continues the numbering
in [`PLAN.md`](../PLAN.md) (steps 19 onward). Same rules: read `C:\code\standards.md` first, one
step per commit, and if this plan and the standard disagree, **stop and ask**.

Design reference: the "Timesheets redesign" canvas (claude.ai artifact, four artboards: Overview,
Timesheets board, Invoices & payroll, Landing). Its numbers came from a simplified Python
simulation of `MockDataGenerator` (same facilities, people, rate rules and status mix), not from
the live API, so expect small differences once wired up. The invoice issued/paid dates on the canvas
are illustrative; the real seed issues and pays invoices on the day it runs.

---

## 0. What exists today (reuse, don't rebuild)

| Where | What it gives the redesign |
|---|---|
| `src/index.css` | Design tokens (`--color-*`, `--space-*`, light + dark). Extend them; components keep using `var(--color-*)` only (standards §26). |
| `components/StatusBadge.tsx`, `ui.tsx` | Badge, Card, Field, Spinner, EmptyState, ErrorState. Restyle, keep the APIs. |
| `components/TimesheetList.tsx` | Becomes the board's **Table** view unchanged in data, restyled. |
| `lib/queries.ts` | `useTimesheets`, `useFacilities`, invoice and payroll queries. |
| `GET /timesheets` (Status, FacilityId filters), approval, invoice, payroll endpoints | Enough for the board v1 with no API change. |
| `MockDataGenerator` | 10 facilities, 28 clinicians, 40 assignments, 12 weeks in every status: the data the charts are designed around. |

---

## 1. Decisions to confirm before step 19

| # | Decision | Recommendation |
|---|---|---|
| R1 | Chart library | **None.** Hand-rolled SVG/CSS components (stacked bar, bar pair, line overlay, sparkline, segmented bar). The charts are simple, it keeps the bundle small and theming on tokens. Revisit only if a chart needs zoom/brush. |
| R2 | Drag and drop on the board | **Phase 2 of the board.** v1 is read-only columns with action buttons on cards. Drag uses `@dnd-kit/core` when added. Only legal moves are droppable: Draft→Submitted (clinician), Submitted→Approved/Rejected (approver), Approved→Invoiced opens the invoice builder. Everything else snaps back. |
| R3 | Dashboard data | New read-only endpoint `GET /reports/summary?weeks=12` returning pre-aggregated weekly rows. Don't aggregate 300+ timesheets in the browser. |
| R4 | Fonts | Geist + Geist Mono (numbers) self-hosted via `@fontsource`, not Google Fonts at runtime. Fallback stays `system-ui`. |
| R5 | Layout shell | Left sidebar for signed-in users; public pages keep a top bar. Sidebar collapses to a top bar + menu button under 900px. |
| R6 | Dark mode | Keep it. Every new token gets a dark value; charts use tokens, not hex. |

---

## 2. Design tokens to add (`index.css`)

| Token | Light | Purpose |
|---|---|---|
| `--color-sidebar-bg` / `-text` / `-active` | `#0e1726` / `#c9d1de` / `--color-primary` | Sidebar |
| `--color-status-draft` | `#64748b` | Board column, badges, pipeline |
| `--color-status-submitted` | `#1d5bd8` | |
| `--color-status-rejected` | `#d9480f` | |
| `--color-status-approved` | `#0b7a5a` | |
| `--color-status-invoiced` | `#5b3fd1` | |
| `--color-chart-regular` / `-ot` / `-dt` / `-call` | `#1d5bd8` / `#f08c2e` / `#9a3d07` / `#a9c3f2` | Hours chart series |
| `--color-chart-billed` / `-paid` | `#1d5bd8` / `#9db8ee` | Billed vs pay |
| `--font-mono` | Geist Mono | Tabular numbers (`font-variant-numeric: tabular-nums`) |
| `--radius-lg` | `0.75rem` | Cards |

Status colours must stay distinguishable by lightness, not hue alone; check 4.5:1 for any text on them.

---

## 3. Steps

### Step 19: App shell and tokens
- Add tokens (§2) and fonts (R4). Restyle `Card`, buttons, tables, `StatusBadge` to the new tokens.
- New `components/Sidebar.tsx`: brand, nav (Overview, Timesheets, Approvals, Assignments; Money: Invoices, Payroll, Pay rules), count pills (submitted count on Approvals), user + role + sign-out at the bottom. Permission filtering reuses `LINKS` + `can(...)` from `Layout.tsx`.
- `Layout.tsx`: signed-in → sidebar + content; signed-out → current top bar. Page header component: title, subtitle, actions slot.
- Done when: every existing page renders inside the new shell in light and dark, `npm run verify` passes.

### Step 20: Chart primitives
- `components/charts/`: `Sparkline`, `StackedBars` (series config + optional line overlay with its own axis), `BarPairs`, `SegmentedBar`, `Legend`, `AxisTicks`. Pure SVG/flex, props in, no data fetching.
- Each chart has an accessible name (`role="img"` + `aria-label` summarising the data) and a visually hidden table fallback.
- Vitest: scaling maths (max, zero values, all-zero series), tick generation, label formatting.

### Step 21: Summary API
- `GET /reports/summary?weeks=12` (permission `TimesheetView`). Response:
  - `weeks[]`: weekStart, regularMinutes, overtimeMinutes, doubleTimeMinutes, onCallCallBackMinutes, billedAmount, payAmount, timesheetCount.
  - `statusTotals[]`: status, count, billedAmount.
  - `facilities[]`: facilityId, name, city/state, paymentTermsDays, activeClinicians, minutes, billedAmount, payAmount, submittedCount, receivableAmount, weeklyBilled[].
  - `receivables`: dueIn7, dueIn8to30, dueIn31to60, overdue (amount + count each); collectedAmount.
  - `payByWorkerType`: w2Amount, contractor1099Amount.
  - `attention[]`: rejected count, submitted older than 7 days, draft invoices (facility, amount), pending corrections.
- Amounts come from the pay engine's calculated lines (bill and pay), not recalculated in SQL. Week buckets use each facility's own week start and zone (D5).
- Service in `DataStorage.Services.Core/Features/Report/`, tests against seeded data, regenerate `api-schema.d.ts`.

### Step 22: Overview page
- New route `/` for staff (replaces the redirect for Admin/AccountManager; clinicians and approvers keep their start pages).
- KPI row (billed, gross margin %, hours with OT share, awaiting approval, open receivables), hours-by-week chart with billed line, pipeline, facilities table with sparklines, needs-attention list, pay by worker type.
- Period switch: 4 / 12 weeks / year to date (query param, passed to the summary API).

### Step 23: Timesheets board
- `/timesheets` gets **Board | Table** switch (remember choice in `localStorage`, wrapped in try/catch). Table = existing `TimesheetList`.
- Columns Draft, Submitted, Rejected, Approved, Invoiced. Header: count, hours, billable amount, fill bar relative to the largest column. Invoiced shows the last 6 weeks only with "show older".
- Card: initials avatar (W-2 / 1099 tint), name, role, facility, week, hours with regular/OT bar, billable amount, tags (OT hours, expenses, resubmitted, "waiting N days" over 7 days, pending corrections, invoice number). Card links to `/timesheets/:id`.
- Filters: search (clinician, role, facility), facility, worker type. Totals line reflects filters.
- API: extend `TimesheetListItem` if needed with `workerType`, `assignmentTitle`, `billAmount`, `overtimeMinutes`, `submittedAt`. One request with no status filter, grouped client-side.
- Column bodies scroll independently; the column row scrolls horizontally on narrow screens.

### Step 24: Board actions (drag and drop)
- Per R2. Card menu actions first (Approve, Reject with reason, Remind approver), then drag with `@dnd-kit`. Optimistic update, roll back on API error, toast with the server's message.
- Keyboard: card menu is the accessible path; drag is an enhancement.

### Step 25: Invoices and payroll pages
- Invoices: KPI row, billed vs pay by week (margin labels), receivables by due date, invoice table with status tabs (All, Draft, Open, Paid, Void) and row actions (Issue, Mark paid, PDF).
- Payroll: batch cards (period, pay date, gross, hours, lines, W-2/1099 split bar, CSV downloads).

### Step 26: Public landing page
- Dark hero with a static product preview (board + billed sparkline), demo-scale facts (10 facilities, 28 clinicians, 12 weeks), four-step flow, the four "numbers hold up" guarantees with icons, who-it's-for, demo CTA band, footer.
- Copy stays as on the current site. No invented customer stats or testimonials.

### Step 27: Tests and polish
- Playwright: board renders all five columns with seeded data; filter by facility; switch to table; overview charts present; invoice tab filter.
- Visual pass at 1440, 1024, 390 widths in light and dark; contrast check on status colours and chart labels.
- Update `documentation/tech-docs/web-app.html` and `AGENTS.md` known gaps.

---

## 4. Definition of done
- `npm run verify` and Playwright pass against the live API with seeded data.
- Every chart has an accessible name and a data-table fallback.
- No hard-coded colours outside `index.css`; dark mode checked on every new page.
- Board v1 (no drag) ships before step 24; drag never allows a transition the API would refuse.
