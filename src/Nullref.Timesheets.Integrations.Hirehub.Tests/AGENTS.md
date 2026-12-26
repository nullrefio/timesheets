# AGENTS.md

xUnit tests for `Nullref.Timesheets.Integrations.Hirehub`: the feed client against a stub `HttpMessageHandler` (URL, bearer token,
cursor, JSON shape, a non-200 throws) and the sync service against a mocked client and mocked `IPlacementChangeApplier` (kill switch,
outcome counts, paging, a HireHub failure returns an error instead of throwing). The create endpoint is covered in
`Nullref.Timesheets.WebsiteApi.Tests/IntegrationIT.cs` and the import rules in
`Nullref.Timesheets.DataStorage.Services.Core.Tests/PlacementImportTests.cs`.
