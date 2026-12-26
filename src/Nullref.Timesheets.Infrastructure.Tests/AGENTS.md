# AGENTS.md

xUnit tests for `Nullref.Timesheets.Infrastructure`. Pure code only: no database, no host.

- `PayEngine/PayCalculatorTests` implements every worked example in `docs/pay-rules.md` section 7 (1-14);
  `LedgerDeltaTests` covers 15-17. **If an expected value here changes, the document changes first.**
- `PayTestBase` holds the standard rate card (Regular 50/65, Overtime 75/97.50, DoubleTime 100/130, Holiday 80/104,
  OnCall 10/15, CallBack 90/120, FlatShift 700/900) and the Chicago week of Monday 2026-10-05.
- `SupportTests` covers rounding, `FacilityCalendar`, `CsvFormat`, password and token primitives and `RolePermissions`.
- Names are `Method_Scenario_Expected`; Arrange/Act/Assert comments where there is more than one step; no weakened assertions.
