<div align="center">

# Timesheets

**Every hour counted once. Billed and paid from the same record.**

A full-stack platform for time capture, approval, invoicing and payroll export for locum and travel clinician assignments.

[**▶ Watch the demo (2 min)**](https://timesheets.cc/demo/demo.mp4) &nbsp;·&nbsp; [**Try it live**](https://timesheets.cc) &nbsp;·&nbsp; [**Engineering highlights**](#engineering-highlights)

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4) ![React 18](https://img.shields.io/badge/React-18-149ECA) ![TypeScript](https://img.shields.io/badge/TypeScript-5-3178C6) ![PostgreSQL](https://img.shields.io/badge/PostgreSQL-EF%20Core-4169E1) ![Status](https://img.shields.io/badge/status-proof%20of%20concept-orange)

<a href="https://timesheets.cc/demo/demo.mp4">
  <img src="docs/images/demo-video.jpg" alt="Watch the two-minute narrated walkthrough" width="900">
</a>

</div>

## The problem

A locum or travel clinician works shifts at a facility. The facility has to agree those hours, be billed at one set of rates, and the clinician has to be paid at another. With paper and spreadsheets the same hours are typed several times, and the copies drift apart.

Here the hours are entered **once**. The approved total, the invoice line and the payroll line are all calculated from that single record.

```mermaid
flowchart LR
    A[Clinician records<br>shifts and expenses] --> B[Facility approves<br>app, email or text]
    B --> C[Pay engine applies<br>rates and overtime]
    C --> D[Facility invoice<br>at bill rate]
    C --> E[Payroll export<br>at pay rate]
```

## What it does

### 1. Record time
- Week grid designed for a phone, with saved shift patterns and copy-from-last-week
- Clock in and out, with an optional location check against the facility
- Expenses, mileage and receipts
- Paper timesheet upload, with optional AI reading of the scan
- Clinicians see their own gross earnings, including a projection for the current week

### 2. Approve
- Approvers can sign off from a private email link without creating a session, or by replying to a text
- Bulk approval, out-of-office delegation, backup approvers, reminders and escalation
- Typed signatures, and flags for unusual weeks such as very long shifts or short rest
- Clinician credential checks that can block a submission until a licence is current
- Approved time is never edited: a correction reverses it, replaces it and is approved again

### 3. Calculate pay
- Weekly 40, California, Alaska, Colorado and Nevada daily overtime, and hospital 8/80
- Holiday, on-call, call-back, per-shift and per-day rates, and meal, housing and per diem stipends
- Separate pay and bill rates with effective dates
- The [pay rules](docs/pay-rules.md) are written down with worked examples, and the examples are tests

### 4. Invoice and collect
- Gap-free invoice numbers, assigned only when an invoice is issued
- PDF invoices with timesheet backup, and every line traceable to its shifts
- Payments and part-payments, reminders, payment links and QuickBooks export

### 5. Run payroll and oversee
- Payroll files for ADP Workforce Now (W-2), contractor bills (1099) and generic CSV, previewed before export
- Staff overview of margin, cash and what is waiting
- A portal for each facility showing spend, open invoices and who is cleared to work
- An audit trail of changes to rates, rules and approved time

> Email, text, card payment, QuickBooks sync and AI reading need provider keys. Without them, messages are stored in an in-app inbox and nothing is sent. Those provider adapters have been tested against fakes only.

## Screenshots

### Record

| My week | Week grid |
|---|---|
| <img src="docs/images/my-week.jpg" alt="Clinician week list and time clock"> | <img src="docs/images/week-grid.jpg" alt="Week entry grid"> |

### Approve

| Approval queue | Approval message |
|---|---|
| <img src="docs/images/approvals.jpg" alt="Approval queue with bulk select"> | <img src="docs/images/approval-message.jpg" alt="Approval request in the message inbox"> |

### Bill and pay

| Timesheet board | Invoices |
|---|---|
| <img src="docs/images/timesheet-board.jpg" alt="Timesheets by status"> | <img src="docs/images/invoices.jpg" alt="Invoices and receivables"> |
| **Where an invoice line came from** | **Payroll batches** |
| <img src="docs/images/line-source.jpg" alt="Invoice line traced to its shifts"> | <img src="docs/images/payroll.jpg" alt="Payroll batches"> |

### Oversee

| Overview | Facility home |
|---|---|
| <img src="docs/images/overview.jpg" alt="Staff overview"> | <img src="docs/images/facility-home.jpg" alt="Facility portal"> |
| **Clinician earnings** | **Audit trail** |
| <img src="docs/images/earnings.jpg" alt="Clinician gross earnings"> | <img src="docs/images/audit-trail.jpg" alt="Audit trail"> |

## Engineering highlights

| Challenge | Approach |
|---|---|
| **Money must reconcile** | `decimal` money with one rounding rule; invoice and payroll lines come from the same calculated lines |
| **Invoice numbers cannot skip** | A counter row incremented inside the issuing transaction, because a database sequence leaves gaps on rollback |
| **Time zones and daylight saving** | NodaTime throughout; weeks and days follow the facility's local time |
| **Overtime rules differ by state** | A pure, database-free pay engine driven by rule definitions and covered by worked examples |
| **Links that act without a login** | Random tokens stored only as hashes, expiring, rate limited and redacted from logs |
| **Access control** | Role permissions and facility scope re-read on each request, so removing access takes effect at once |
| **Unsafe spreadsheet content** | CSV exports neutralise formula injection |
| **API and website staying in step** | TypeScript types generated from the API's OpenAPI document |

```mermaid
flowchart TB
    W[React and TypeScript website] -->|REST| API[ASP.NET Core API]
    API -->|MediatR| S[Feature services]
    S --> P[Pure pay engine]
    S --> DB[(PostgreSQL via EF Core)]
    S --> X[Adapters: email, SMS, payments,<br>QuickBooks, AI, geolocation]
```

**Scale of the codebase:** 30 API controllers, 175 endpoints and 44 database entities.

**Testing:** about 1,000 .NET tests and 450 website tests, all passing as of December 2026. The .NET tests use an in-memory database, so row locking and relational constraints are not covered by them.

**Stack:** .NET 10, ASP.NET Core, EF Core, PostgreSQL, MediatR, NodaTime, React 18, Vite, TypeScript, TanStack Query, Docker and nginx.

## Try the live demo

Open [timesheets.cc](https://timesheets.cc) and go to sign in. Demo accounts are filled in for you, so you can look around as different roles.

| Role | What to look at |
|---|---|
| Facility approver | The approvals queue: review hours and flags, then approve or reject |
| Billing | Build an invoice, then trace a line back to its shifts |
| Payroll | Preview a payroll batch in each file layout |
| Account manager | Facilities, assignments, rate cards and credentials |
| Administrator | The overview, users and audit trail |

It is a shared **proof of concept** with made-up people and facilities. It has not been used with real clinicians or real money, and it calculates gross amounts only: tax, withholding and payment happen elsewhere.

## Run it locally

**You need:** .NET SDK 10, Node 20+, PostgreSQL, and the private `Nullref.*` NuGet packages (the feed in `src/nuget.config`, by default `C:\code\nullref-nuget`). Without those packages the .NET projects will not build.

**1. Settings.** Create a git-ignored `appsettings.development.json` beside `appsettings.json` in `WebsiteApi` (connection string, a development JWT signing key, the website base URL) and in `DataStorage.Migrations` (connection string). The local database is:

```
Host=localhost;Database=timesheets;Username=postgres;Password=postgres
```

**2. Database and demo data.** The demo data run clears all existing data in the target database first.

```bash
cd src
dotnet build Nullref.Timesheets.slnx
dotnet run --project Nullref.Timesheets.DataStorage.Migrations
dotnet run --project Nullref.Timesheets.MockData.TestHarness -- --connection "Host=localhost;Database=timesheets;Username=postgres;Password=postgres"
```

**3. API** (port 6280):

```bash
ASPNETCORE_ENVIRONMENT=Development dotnet run --project Nullref.Timesheets.WebsiteApi
```

In PowerShell, set `$env:ASPNETCORE_ENVIRONMENT='Development'` first, then run the `dotnet run` command.

**4. Website** (port 5724, proxies `/api` to the API):

```bash
cd src/Nullref.Timesheets.Website
npm install
npm run dev
```

Open <http://localhost:5724>. The demo password for a local copy is in [`deploy/README.md`](deploy/README.md).

**Tests:**

```bash
cd src && dotnet test Nullref.Timesheets.slnx        # .NET
cd src/Nullref.Timesheets.Website && npm run verify  # typecheck, lint, format, unit tests, build
```

## Project layout

| Path | Contents |
|---|---|
| `src/` | .NET solution (domain, data, services, API, integrations, tests) and the React website |
| `deploy/` | Dockerfiles, nginx and compose template. See [the deploy guide](deploy/README.md) |
| `docs/` | [Pay rules](docs/pay-rules.md), [payroll layouts](docs/payroll-layouts.md) and plans |
| `documentation/` | Feature tour and technical pages (open the HTML locally) |
| `demo/` | [The scripted pipeline that records and narrates the demo video](demo/README.md) |

## License

Copyright (c) 2026 Chris Davis. Free for noncommercial use under the [PolyForm Noncommercial License 1.0.0](LICENSE).
All other rights are reserved. **For commercial use, contact Chris Davis at [cdavis@nullref.io](mailto:cdavis@nullref.io).**
