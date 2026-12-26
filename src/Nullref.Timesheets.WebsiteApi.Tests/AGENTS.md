# AGENTS.md - Nullref.Timesheets.WebsiteApi.Tests

Integration tests over the real API host. Read [`../Nullref.Timesheets.WebsiteApi/AGENTS.md`](../Nullref.Timesheets.WebsiteApi/AGENTS.md) first.

- `CustomWebApplicationFactory` swaps PostgreSQL for the in-memory provider, turns recurring jobs off and supplies the JWT settings. Use
  `CreateClientFor(UserRoleConstants.X)` for an authenticated client; `new CustomWebApplicationFactory(new() { ["Key"] = "value" })` to override a setting.
- Name classes `*ControllerIT`; build URLs from the controllers' `internal const` paths. Every controller gets a 401 test.
- `ApiSpecTest` regenerates `Nullref.Timesheets.Website/openapi.json` (Debug) or fails when it is stale (Release).
- `ServiceInstallerTests` resolves every `[ScopedLifetime]` service and checks every MediatR request has a handler: a missing attribute is a red build.
- Run: `dotnet test Nullref.Timesheets.WebsiteApi.Tests` (restore needs the local Nullref feed).

## Step 13 additions

- `ControllerITBase<T>` + one `*ControllerIT` per controller: every action, called without a token, must answer 401 (the action list comes from
  reflection). `ApprovalLinkControllerIT` is the exception because the whole controller is anonymous; its contract is a uniform 404.
- `WorkflowIT` drives record -> submit -> approve -> invoice -> pay through HTTP with one client per role.
- `[assembly: CollectionBehavior(DisableTestParallelization = true)]` (AssemblyInfo.cs).
