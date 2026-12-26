<div align="center">

# Timesheets

**Every hour counted once. Billed and paid from the same record.**

Time capture, approval, invoicing and payroll export for locum and travel assignments.

[**Live demo: timesheets.cc**](https://timesheets.cc)

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4) ![React 18](https://img.shields.io/badge/React-18-149ECA) ![TypeScript](https://img.shields.io/badge/TypeScript-5-3178C6) ![PostgreSQL](https://img.shields.io/badge/PostgreSQL-EF%20Core-4169E1) ![Status](https://img.shields.io/badge/status-proof%20of%20concept-orange)

<img src="docs/images/home.jpg" alt="Timesheets home page" width="900">

</div>

> **Proof of concept.** Built and tested, but not yet used with real clinicians or real money. It calculates gross hours and amounts only: tax, withholding and payroll payment happen elsewhere. All people and facilities shown are demonstration data.

## What it does

A clinician works shifts at a facility. The facility agrees the hours, is billed at one set of rates, and the clinician is paid at another. Here the hours are entered once, and everything after that is calculated from that record.

```mermaid
flowchart LR
    A[Clinician records<br>shifts and expenses] --> B[Facility approves<br>app, email or text]
    B --> C[Pay engine applies<br>rates and overtime]
    C --> D[Facility invoice<br>at bill rate]
    C --> E[Payroll export<br>at pay rate]
```

| Area | Highlights |
|---|---|
| **Time capture** | Week grid, clock in and out with an optional location check, shift patterns, expenses and mileage, paper timesheet upload with optional AI reading |
| **Approval** | One-time email link with no sign-in, reply by text, bulk approve, delegation, backup approvers, typed signatures, anomaly flags |
| **Pay rules** | Weekly 40, California, Alaska, Colorado and Nevada daily, hospital 8/80, holidays, on-call, call-back, flat rates, stipends |
| **Billing** | Gap-free invoice numbers, PDF with timesheet backup, payment links and reminders, QuickBooks export |
| **Payroll** | Generic CSV, ADP Workforce Now (W-2) and contractor (1099) layouts |
| **Oversight** | Overview with margin and cash, facility portal, credential tracking, audit trail, weekly digest |

Email, text, card payment, QuickBooks sync and AI reading need provider keys. Without them messages are stored in the in-app inbox and nothing is sent. The provider adapters have been tested against fakes only.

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

## How to use it

| Role | Start at | Typical steps | Demo account |
|---|---|---|---|
| Clinician | My week | Start the week, enter shifts and expenses, save, submit | `avery.dunmore@example.test` |
| Facility approver | Approvals, or the emailed link | Review the hours and flags, then approve or reject with a reason | `approver1@example.test` |
| Billing | Invoices | Build a draft for a facility and period, issue it, record payment | `billing@example.test` |
| Payroll | Payroll | Build a batch, preview it, export the file | `payroll@example.test` |
| Administrator | Overview | Set up users, facilities, assignments and rate cards | `admin@example.test` |

Account managers run facilities, assignments and approvals. Viewers have read-only access. The demo password for a local copy is in [`deploy/README.md`](deploy/README.md).

## Run it locally

**You need:** .NET SDK 10, Node 20+, PostgreSQL, and the private `Nullref.*` NuGet packages (the feed in `src/nuget.config`, by default `C:\code\nullref-nuget`).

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

Open <http://localhost:5724>.

## Tests

```bash
cd src && dotnet test Nullref.Timesheets.slnx        # .NET, on the in-memory provider
cd src/Nullref.Timesheets.Website && npm run verify  # typecheck, lint, format, unit tests, build
```

## Project layout

| Path | Contents |
|---|---|
| `src/` | .NET solution (domain, data, services, API, integrations, tests) and the React website |
| `deploy/` | Dockerfiles, nginx and compose files. See [the deploy guide](deploy/README.md) |
| `docs/` | [Pay rules](docs/pay-rules.md), [payroll layouts](docs/payroll-layouts.md) and plans |
| `documentation/` | Feature tour and technical pages (open the HTML locally) |
| `demo/` | [Scripted demo video pipeline](demo/README.md) |

## More

- [Pay rules](docs/pay-rules.md): how overtime, holidays and stipends are worked out, with examples
- [Implementation plan](PLAN.md)
- [Developer notes and known gaps](src/AGENTS.md)
