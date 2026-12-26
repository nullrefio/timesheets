# AGENTS.md

## What this is

The React 18 + Vite + TypeScript website for Nullref.Timesheets: a phone-first week entry for clinicians, an approval queue, a
public approve-by-link page, and staff pages for assignments and rate cards, timesheets, invoices and payroll batches. The
governing reference is `C:\code\standards.md` section 26; the API it talks to is `../Nullref.Timesheets.WebsiteApi`.

A footer on every page says this is a proof of concept.

## Commands

```
npm install
npm run dev            # port 5724; /api is proxied to http://localhost:6280
npm run verify         # typecheck, lint, format:check, test, build (run before every commit)
npm run format         # prettier --write
npm run api:types      # regenerate src/lib/api-schema.d.ts from openapi.json
npm run api:types:check
npm run test:e2e:install  # once: downloads Chromium for Playwright
npm run test:e2e -- --project=mocked   # real UI in Chromium, fake API (no backend)
npm run test:e2e -- --project=live     # real API + seeded database; variables are listed in e2e/flows.live.spec.ts
npm run generate       # refetch openapi.json from the running API, then regenerate the types
```

`openapi.json` is written by the API's `ApiSpecTest` and committed; the generated types must match it
(`api:types:check` fails otherwise).

## Layout

| Path                 | Role                                                                                                                                                                                                                                                                                                                                                                                                                                                               |
| -------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `src/lib/api.ts`     | The only code that calls `fetch`. Typed from the generated schema. Fires `UNAUTHORIZED_EVENT` on a 401 that carried a token.                                                                                                                                                                                                                                                                                                                                       |
| `src/lib/queries.ts` | The one data layer: a single `queryKeys` factory, read hooks, invalidating mutation hooks.                                                                                                                                                                                                                                                                                                                                                                         |
| `src/lib/format.ts`  | Dates, times, minutes, money. Local date-times are shown as written and never converted through the browser zone.                                                                                                                                                                                                                                                                                                                                                  |
| `src/auth/`          | `AuthProvider` (token in sessionStorage, account from `/auth/me`, the single 401 listener) and `RequirePermission`.                                                                                                                                                                                                                                                                                                                                                |
| `src/components/`    | `StatusBadge` (the only source of status words and tones), `ui.tsx` (Button, Field, Card, states, ConfirmDialog), forms and lists.                                                                                                                                                                                                                                                                                                                                 |
| `src/pages/`         | One lazy-loaded page per route; `App.tsx` gates each with `RequirePermission`. `Messages` (inbox), `NotificationSettings` and `Profile` are open to every signed-in role; `/settings/users` needs `UserView`. `AccountLinks` holds the public pages for forgot password, reset (`/reset-password/:token`, `/r/:token`), invitation (`/invite/:token`, `/i/:token`) and sign-in link (`/sign-in-link/:token`, `/s/:token`); `/a/:token` is the short approval link. |
| `src/index.css`      | Design tokens on `:root` with a `[data-theme='dark']` override.                                                                                                                                                                                                                                                                                                                                                                                                    |

## Rules

- No `fetch` in components; no copying server data into `useState`; no `useEffect` that syncs server data.
- Colours only through `var(--color-*)`. ESLint rejects hex literals in TypeScript.
- Enums are compared as the names the API sends (`'Approved'`, never numbers).
- Every list or detail shows loading, error (the server's own message) and empty states. Nothing is invented on error.
- Irreversible actions (delete, submit, issue, void, export, reject) go behind `ConfirmDialog` that says what will happen.
- A 403 does not sign the user out; a 401 with a token does, in one place only.
- Browser storage is wrapped in try/catch (`src/lib/storage.ts`): the token falls back to memory.

## Known gaps

- The `mocked` Playwright project (16 flows; the inbox flow added in step 28 has **not been run in a browser** because the build VM lacks Chromium's system libraries: sign-in failure, enter a week and submit, approve from the queue, approve by link,
  issue an invoice, permission gate, theme, footer, overview, the board with its menu and drag, invoices, payroll) passes in Chromium against `e2e/fakeApi.ts`. That fake is hand-written, so
  it proves the UI, not the wire contract. In a container set `E2E_CHROMIUM_PATH` to an installed Chromium.
- The `live` project (`e2e/flows.live.spec.ts`) has **never been run**: it needs the API on port 6280 and a seeded PostgreSQL.
  Approve-by-link there needs a token or short code taken from the seeded database's `notification_message` rows (the inbox), passed as `E2E_APPROVAL_LINK`.
- Role permissions come from `/auth/me`; the route guards only save a round trip, the API is the authority.
- Receipts can be attached but not previewed or downloaded in the UI yet.
- Paged lists (step 30): timesheets (table view, approvals, my week), invoices, payroll batches, messages and users call the API with `usePaging()` (`lib/paging.ts`),
  which keeps `page`, `size`, `sort` and `q` in the URL, and render `Pager`, `SortHeader` and `SearchBox`. Changing a filter, the sort, the size or the search goes back
  to page 1. The hooks use `keepPreviousData` so the table does not blank while the next page loads. The board loads `GET /timesheet/board` (server totals per column,
  first 25 cards) and each column's "Load more" fetches the next page of that status; the column header numbers are the server's, so they stay right with few cards
  loaded. `useBoardActions` moves a decided card between the cached board columns and fixes the counts until the refetch.
- Week grid (step 31): an editable timesheet opens on `WeekGrid` (`components/WeekGrid.tsx`, logic and tests in `lib/weekGrid.ts`); the old one-shift form is the Detail tab (`?view=detail`).
  The grid keeps its own rows and applies each bulk save's result itself, so a refetch never discards half-typed rows; Submit is disabled while it has unsaved changes. Times are typed (`7a`, `7:30p`, `19:00`;
  a bare `7` is refused), overnight is inferred when the end is not after the start, and day and week totals are computed in the facility's zone so a daylight-saving night shows 13 or 11 hours.
  Shift patterns (`ShiftPatterns.tsx`) are edited from the grid and, for staff, on the Assignments page. The Playwright flow for the grid is written against `e2e/fakeApi.ts` and has not been run (no Chromium in the build VM).
- The Playwright flows for the board's "Load more" and the table's paging and sorting (`e2e/flows.mocked.spec.ts`) were written against `e2e/fakeApi.ts` but have never
  been run: Chromium cannot start in the build VM. The same behaviour is covered by vitest (`Board.test.tsx`, `Invoices.test.tsx`, `Approvals.test.tsx`, `paging.test.tsx`).
- The invoice-number tag on board cards is not shown: the timesheet list model carries no invoice number.
- Dragging is mouse and touch only; the card actions menu is the keyboard path.
- Colour contrast is checked from the tokens (`src/tokens.test.ts`), not from rendered pages.
- Expenses (step 32): `ExpenseSection` groups an expense with its pending correction and keeps earlier versions in an "Earlier versions" list (`lib/expenses.ts`); `ExpenseForm` shows a read-only mileage amount from the server's rate quote (`mileageAmount` uses integer maths and must match the server's rounding); `ReceiptThumb` fetches the receipt as a blob. A submit error on `Expenses.<id>` scrolls to and focuses the row `expense-<id>`. `/settings/expense-rules` edits mileage rates and each facility's markup, caps and receipt threshold.
- Attestation (step 33): `SignDialog` (certify box plus typed full name, stays open on a refused name) is the submit dialog and the approve dialog when `approverAttestationRequired` is set (timesheet page and the emailed-link page). Signatures and a "Download backup PDF" button are in the timesheet History card; the invoice page has "Download timesheet backup". The clinician statement text is duplicated in `SignDialog.tsx` and `AttestationRules.ClinicianStatement`.
- Time clock (step 34): `ClockCard` sits at the top of My week. It asks the browser for a position on every punch (`lib/clock.readPosition`, null when refused, so the punch goes without one), counts up from `clockedInUtc` once a second, shows Start/End break, and offers "Discard this session" when the session is over 24 hours old. A clock-out toasts the shift it made. The timesheet History card lists the week's punches with where each was made (`ClockPunches`).
- Paper timesheet upload (step 35): `ScanCard` (below the grid) uploads PDF/JPG/PNG/HEIC up to 10 MB (`lib/scans.scanProblem` checks type and size first), lists the scans with the server's message, and opens one beside the grid (`ScanViewer`; a HEIC photo is offered as a download). When the reader understood a scan, `WeekGrid` offers "Fill the week from this scan": `lib/weekGrid.applySuggestions` puts the shifts in as unsaved rows marked "From scan, not saved", marks doubtful fields (`data-unsure`, plus a "Check:" line, because colour alone is not enough), never touches a day that already has hours, and clears a mark when the person edits that field. Nothing is saved until Save week.
