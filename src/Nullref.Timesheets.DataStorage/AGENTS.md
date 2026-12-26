# AGENTS.md (DataStorage)

EF Core data layer: entities in `Entity/`, relationship and unique-index mappings in `Configuration/`,
`DataContext`, and `DataContextExtensions.UseTimesheetsNpgsql` (the one place Npgsql is wired, plus a
slow-query interceptor over 1 s). Read [`SCHEMA.md`](SCHEMA.md) for the tables.

## Rules (standards.md §3-§5, applied)

- Entities derive from `AuditableEntityBase`; PK is `Guid Id { get; internal set; } = Guid.NewGuid()` with `[PrimaryKeyExtended(clustered: false)]`.
- Every string has `[MaxLength(MaxLengthValues.X)]`; every non-nullable value type has `[Required]`; every enum has `[EnumConstraint]` (validation only - the package emits no CHECK).
- Indexes are `[Indexed]`. **Unique ones are also declared fluently** (see src/AGENTS.md deviation 1). Filtered: `Invoice.InvoiceNumber`.
- Relationships live only in `Configuration/*Configuration.cs`. FK actor/ledger columns that outlive their row are bare Guids with no FK: `ApprovalEvent.ActorUserId`, `ApprovalLink.ApproverUserId`, `InvoiceLine.TimesheetId`, `PayrollBatchLine.TimesheetId`.
- **Ledger tables**: `InvoiceLine` (issued invoices) and `PayrollBatchLine` (exported batches) record what was billed and paid per timesheet and rate key; a later correction is the difference between the recalculation and the ledger.
- **Append-only**: `ApprovalEvent` is never updated or deleted.
- Approved `ShiftEntry` rows are never edited: a correction is a new row with `AdjustsEntryId`.
- `InvoiceNumberCounter` is incremented under a row lock inside the issuing transaction (gap-free).
- Never pass a tracked entity between contexts; pass ids.

## Generation

`Entity/` and `Configuration/` were produced from a compact spec and then become hand-owned source: edit them directly from here on.

## Known gaps / verification status

Compiles; a smoke test that builds the context (MaxLength/Required guards) runs in `Services.Core.Tests`. Never applied to PostgreSQL.
