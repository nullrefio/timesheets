# AGENTS.md (DataStorage.Migrations)

`DataMigrationContext : DataContext` (history table `__ef_migration`), `DesignTimeDbContextFactory`
(connection string from `POSTGRES_CONNECTION_STRING`, default local database `ts`), the migrations,
and the runner `Program` (applies `Database.MigrateAsync()` and exits; configuration via `StandardConfig`).

- Always add a migration naming the context: `dotnet ef migrations add <Name> -p . -s . --context DataMigrationContext`.
- Then: copy `[DbContext]`/`[Migration]` from the `.Designer.cs` onto the migration class, delete the Designer, file-scoped namespace, `#nullable disable`.
- The API never migrates or seeds on startup. No permission or seed rows in migrations.
- No `appsettings.development.json` is committed; set `ConnectionStrings__Default` or create a local (gitignored) one.

## Known gaps / verification status

`InitialCreate` was generated against the model on SDK 10.0.402 and compiles; its SQL has **never been
applied to PostgreSQL**. Check the unique indexes (`ix_app_user_email`, `ix_invoice_invoice_number` filtered) and the `numeric(12,2)` columns on first apply.
