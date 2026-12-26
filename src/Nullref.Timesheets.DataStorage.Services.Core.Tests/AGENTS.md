# AGENTS.md

Service-level tests: the real service graph (installed with `InstallServicesAllAssemblies`) over a fresh InMemory database per test.

- `ServiceHarness` pins the clock to **2026-10-14 12:00 UTC** and lets a test choose the caller (`SignInAs`). Services read the
  caller from `IUserContextService`, exactly as in the API.
- `Scenario` seeds one facility, its approver, a second facility with its own approver, an active assignment with a rate card
  (Regular 50/65, Overtime 75/97.50), and one user per role. `ApprovedWeek()` drives a week through the real services.
- Unknown, used and expired approval tokens all give `EntityNotFoundException` on purpose; tests assert that sameness.
- InMemory does not enforce transactions, locks or unique indexes: relational behaviour is **not** covered here.
