# AGENTS.md (Infrastructure)

Cross-cutting code with **no EF dependency**.

| Type | Purpose |
|---|---|
| `PasswordHasher`, `PasswordPolicy` | PBKDF2-HMAC-SHA256, 210,000 iterations, `iterations.salt.hash`; policy: 10+ chars, a letter and a number. |
| `SecureToken` | 256-bit URL-safe tokens; only the SHA-256 hash is stored (`ApprovalLink.TokenHash`). |
| `JwtSettings`, `ApprovalLinkSettings` | Bound from `Jwt` and `ApprovalLink` config sections. The signing key ships empty. |
| `RolePermissions` | Role → permission map. Clinicians never hold `BillRateView`; approvers never hold `PayRateView`. |
| `MoneyRounding` | USD, 2 decimals, half away from zero, at line level (PLAN.md D8). |
| `CsvFormat` | CSV field escaping and the spreadsheet formula-injection guard (`SanitizeText`); numbers bypass the guard so negatives stay numeric. |
| `Validate()`, `AutoTrimAttribute`, `HtmlSanitize()` | Model validation entry point and input sanitising. |
| `ConfigurationProviders/StandardConfig` | The one configuration source order for runnables. |

## Known gaps / verification status

Compiles. `Nullref.Timesheets.Infrastructure.Tests` (rounding, password, token, role map) is added in step 13.

## PayEngine

`PayEngine/PayCalculator.Calculate(PayInput)` is the pay engine: a pure function from effective shifts, rate lines and holidays
to `PayLine`s. It is the executable form of `docs/pay-rules.md`; the worked examples there are its tests. Change the rule in the
document and the engine together, and add the example. `MissingRateException` means the card lacks a rate the timesheet needs.
