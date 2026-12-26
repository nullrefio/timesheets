# AGENTS.md

## What this is

How placements made on another platform reach Timesheets as **draft assignments** (PLAN.md D4, step 17). Two halves:

1. **Create** (not in this project): `POST /api/v1/integration/placement` in the API, backed by `PlacementImportService` in
   `Services.Core/Features/PlacementImport`. The platform that knows the clinician *and the facility* (a recruiting system, or a HireHub
   hook) calls it with `X-Integration-Key`. Source-neutral: nothing in it is HireHub-specific except the name `HireHub` that the
   poller uses as `Source`.
2. **Keep up to date** (this project): `HirehubPlacementSyncJob` polls HireHub's placement change feed every 15 minutes and applies
   extensions, early ends and cancellations to assignments that were already imported.

Why two halves: HireHub's feed (`GET /api/v1/assignments`) carries the application, candidate and job external ids, the status,
the dates and the extension count, and **never the facility or any rate**. So a placement can only be created by a caller that
knows the facility. A placement the feed reports that was never created is counted as `NotImported` in the poll's log line, so
staff can see it is waiting for its create call.

## The create call

```
POST /api/v1/integration/placement        X-Integration-Key: <Integration__ApiKey>
{ "source": "HireHub", "reference": "<HireHub application external id>", "clinicianEmail": "...",
  "facilityReference": "<facility.external_reference>", "startDate": "2026-11-02", "endDate": "2027-01-29",
  "title": "Locum RN", "cancelled": false }
```

- Idempotent on `(source, reference)`. A repeat with the same dates answers `Unchanged`; changed dates answer `Updated`.
- Never creates clinicians or facilities. The clinician is matched by email (ignoring case) to a clinician staff already set up;
  the facility by `external_source = source` and `external_reference = facilityReference`. Otherwise `Skipped` with
  `clinician_unknown` / `facility_unknown`, and the sender can send it again later.
- The assignment is a **Draft** with overtime rule `None` and **no rate card**; nothing can be approved until staff add rates and
  make it Active. Dates move only if no timesheet is stranded (`timesheets_outside_dates`); a cancel is refused once timesheets
  exist (`has_timesheets`); a Completed or Cancelled assignment is left alone (`assignment_closed`).
- `HireHub` is the `source` the poller applies changes under, and `reference` must be the application external id, because that is
  what the feed returns as `applicationExternalId`.
- The endpoint answers 404 until `Integration:ApiKey` is set (32 characters or more), 401 for a missing or wrong key, and is
  rate limited (`RateLimit:IntegrationPerMinute`, 120).

## Layout

| Path | Role |
|---|---|
| `Services/HirehubPlacementClient.cs` | `IHirehubPlacementClient.GetChanges(updatedSince, page)`: one `HttpClient` call with the bearer token. |
| `Services/HirehubPlacementSyncService.cs` | Pages the feed and calls `IPlacementChangeApplier.ApplyChange`; returns counts; never throws for a HireHub failure. |
| `Jobs/HirehubPlacementSyncJob.cs` | Every 15 minutes (UTC). Does nothing until `Hirehub` is configured. Found by `RecurringJobHostedService` through its assembly list. |
| `Models/HirehubFeed.cs` | The wire DTOs and `HirehubSyncResult`. |
| `HirehubServiceCollectionExtensions.cs` | Registers the settings and the named HTTP client. |

`HirehubSettings` is in `Infrastructure` (`Hirehub` section: `Enabled`, `BaseUrl`, `ApiToken`, `LookbackHours`). Off by default.

## Rules

- Stateless: no cursor is stored. Each poll looks back `LookbackHours` (48) and applying a change twice is a no-op, so an outage heals
  itself on the next poll inside that window.
- The poller never creates assignments and never changes status except a cancellation of an assignment without timesheets.
- Secrets (`Hirehub__ApiToken`, `Integration__ApiKey`) come from environment variables, never from a file.

## Known gaps / verification status

- **The recruiting side was not changed.** The brief was read-only access to `C:\code`, so no hook was added there.
  That repo (or HireHub) has to call the create endpoint when a placement is made; until then no assignment is created
  automatically, and staff can still create one by hand.
- Written against the shape of `IntegrationAssignmentModel` in `C:\code\HireHub` (generated client source). **Never run against a
  live HireHub.** The pinned client package (`Nullref.HireHub.IntegrationApi.ApiClient` 2026.1002.2230) has no assignments call,
  which is why the poller uses a plain `HttpClient`; replace `HirehubPlacementClient` if a newer package is adopted.
- A feed item whose candidate or job maps to nothing here is not matched by candidate or job; matching is by application id only.
- The poll cannot tell a clinician's email changed on the other side; the create call is the only place an email is used.
