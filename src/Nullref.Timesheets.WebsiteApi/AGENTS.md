# AGENTS.md - Nullref.Timesheets.WebsiteApi

The REST API (ASP.NET Core, v1, MediatR, Swagger). Read [`../AGENTS.md`](../AGENTS.md) and `C:\code\standards.md` first.
Port `6280`; Swagger UI at `/api/swagger` in Development only; the contract is always served at `/swagger/v1/swagger.json`.

## Rules

- **Controllers are thin and MediatR-only.** Derive from `AppControllerBase`, inject `(ILoggerFactory, IMediator)` and nothing else, one
  `_mediator.Send(new …Query/Command(...))` per action. No caller id (the user context carries it), no `DataContext`, no try/catch,
  no null-check-then-`NotFound()`. The only code an action may carry is a boundary check on a file upload (`CreateReceipt`).
- Every action has `[SwaggerOperation]`, `[HasPermission(...)]` (OR semantics) or `[HasPermissionSkipValidate]`, `[FromRoute|FromBody|FromQuery, Required]`
  on every parameter (`IFormFile` is the one exception: Swashbuckle rejects `[FromForm]` on it), and a name whose prefix matches its verb
  because `DefaultApiResponses` derives the documented responses from it: `Get…` 200, `GetFile…` 200 file, `Create…` 201, `Update…` 200,
  `Execute…` 200, `Delete…` 204, plus the `…NoReturn` forms. A POST that does something (submit, issue, approve, login) is `Execute…`.
- Routes are `api/v{version:apiVersion}/{kebab-singular}`; each controller has `internal const string ControllerMainPath` and a constant per
  sub-path. Nested resources live in `Controllers/<Parent>/<Parent><Child>Controller.cs` and build their path from the parent's constant.
- **The role gate is the first check, not the only one.** `[HasPermission]` asks `IPermissionChecker` (role re-read from the database); the
  service then applies the same permission and the ownership or facility scope. Removing an attribute must never open data.
- Enums travel as **names**; dates as NodaTime `LocalDate`/`LocalDateTime` (ISO 8601, including in the query string, via `NodaTimeModelBinderProvider`).
- Errors come from `ExceptionHandlerMiddleware` only: 404/409/422/401/403/423/400/500, body `ErrorMessageResponseModel` (422 adds `errors` keyed by
  field). A 500 never shows an internal message.

## Pipeline order (Program.cs)

forwarded headers → Serilog request logging (redacted path) → developer page (Development) → **exception handler** → security headers → swagger →
routing → rate limiter → authentication → **UserContextMiddleware** → authorization → controllers.
The exception handler must come after the developer page, and `UserContextMiddleware` must come after authentication (it reads `HttpContext.User`)
and before authorization.

## Anonymous endpoints

`POST auth/login`, the three `approval-link/{token}` routes and `POST integration/placement` only. The last has no user: `[RequireIntegrationKey]` checks `X-Integration-Key` against `Integration:ApiKey` (32+ characters, constant-time; unset means 404), and it is limited by `RateLimit:IntegrationPerMinute`. See `Nullref.Timesheets.Integrations.Hirehub/AGENTS.md`. Both are rate limited per client address (`RateLimit:LoginPerMinute`,
`RateLimit:ApprovalLinkPerMinute`); there is also a global per-address limit. An unknown, expired or used approval token is a uniform 404.
**The token is a bearer credential in the URL path**: request logs and error logs go through `PathRedactor` (`/approval-link/{token}`).
Do not log `HttpContext.Request.Path` directly anywhere. Behind a proxy, `X-Forwarded-For` is honoured, so the proxy must be the only way in
(an open API port lets a caller spoof the address and dodge the limiter).

## Configuration

`WebApplication.CreateBuilder` default chain (not `StandardConfig`; see the root deviations). The host **throws at boot** when `Jwt:SigningKey`
(32+ characters), `Jwt:Issuer`, `Jwt:Audience` or `ConnectionStrings:Default` is missing. Deployments set `ConnectionStrings__Default`,
`Jwt__SigningKey`, `ApprovalLink__WebsiteBaseUrl`, `Invoice__AgencyName`, `Integration__ApiKey`, `Hirehub__ApiToken` … as environment variables.

## Recurring jobs

`RecurringJobHostedService` (a `BackgroundService`) wakes once a minute and runs every `RecurringJobBase` whose `CronSchedule` is due, each in a
fresh scope, built with `ActivatorUtilities` (jobs have no interface, so the attribute installer does not register them by type). Switch off with
`RecurringJobs:Enabled=false` (tests do). Run **one** instance with jobs enabled: there is no leader election.

## Contract

`Nullref.Timesheets.WebsiteApi.Tests/ApiSpecTest` writes `../Nullref.Timesheets.Website/openapi.json` from the running API. Debug build: a difference
rewrites the file; Release: it fails. After it rewrites, regenerate the website client (`npm run generate:api`, step 15) and commit both files.

## Tests

`Nullref.Timesheets.WebsiteApi.Tests` boots the real `Program` through `CustomWebApplicationFactory` (in-memory database, jobs off, settings supplied in
code). `CreateClientFor(role)` makes an account and returns a client with its bearer token. In-memory means no SQL: `InvoiceNumberGenerator` has a
non-relational fallback for exactly this.
