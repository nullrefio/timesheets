# AGENTS.md

Console runner for `MockDataGenerator`. Options: `--connection`, `--in-memory`, `--seed`, `--scale demo|small` (default `demo`), `--clinicians <n>`.

```
dotnet run --project Nullref.Timesheets.MockData.TestHarness -- --connection "Host=localhost;Database=timesheets;Username=postgres;Password=postgres"
dotnet run --project Nullref.Timesheets.MockData.TestHarness -- --in-memory        # about 15 s, nothing kept
```

`ConnectionStrings__Default` works instead of `--connection`; `--seed <n>` changes the random seed. Migrate first
(`dotnet run --project Nullref.Timesheets.DataStorage.Migrations`). Every run first clears all existing data, then generates fresh mock data. Exit codes: 0 done, 2 usage.
