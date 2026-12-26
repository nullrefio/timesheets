# AGENTS.md

## What this is

The reader behind paper-timesheet upload (PLAN.md step 35). `ClaudeDocumentExtractor` implements `IDocumentExtractor` (defined in
`Services.Core/Features/TimesheetDocument/Services/IDocumentExtractor.cs`) with the Claude Messages API: the scan goes in as an `image` or `document` block, the
model is forced to call the `record_timesheet` tool, and the tool input is returned as raw JSON.

## Rules

- Registered only when `Ai:ApiKey` is set and `Ai:BaseUrl` is an absolute URL (`AddAiIntegration`). Without it there is no `IDocumentExtractor`, and
  `TimesheetDocumentService` stores the scan with status `NotAttempted`. Set `Ai__ApiKey` (never commit a value) on every environment that should read scans.
- The extractor throws on any HTTP or shape problem; `TimesheetDocumentService` catches that and stores the scan as `Failed`. It never lets a reader failure fail an upload.
- The reader's answer is never trusted: `DocumentExtraction.Parse` (Services.Core) validates it against the schema and the week before anything is stored or shown.
  Suggestions are never saved as shifts; only the clinician's Save does that.
- HEIC and images over 5 MB are not sent (the API does not take them); the service marks those `Unsupported`.
- The schema constant lives in Services.Core (`DocumentExtraction.SchemaJson`) so the validator and the tool schema cannot drift apart.

## Tests

`Nullref.Timesheets.Integrations.Ai.Tests` drives the extractor through a fake `HttpMessageHandler`. No test reaches the live API.
