# AGENTS.md (Domain.Types)

Every `…Constants` enum plus `DatabaseConstantValues`. No dependencies, so any layer can reference it.

- Names end in `Constants`. Values are `int`, explicit, start at `Unknown = 0`, and are **never renumbered or reused**; only append.
- User-visible enums carry `[Display]`/`[Description]`.
- `PermissionConstants` + `PermissionCategoryExtensions.GetCategoryForPermission`: a new permission needs an enum value **and** a category case. Which role holds what is `RolePermissions` in Infrastructure.
- `DatabaseConstantValues.MoneyColumnType` (`numeric(12,2)`) is the money/rate column type.

## Known gaps / verification status

Compiles. No tests of its own.
