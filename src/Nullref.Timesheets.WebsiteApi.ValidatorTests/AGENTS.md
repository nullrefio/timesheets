# AGENTS.md

Convention tests that read the API and Services.Core assemblies by reflection. They report every violation at once and each
class starts with a count guard so a broken reflection query cannot pass vacuously.

- Actions: `[SwaggerOperation]` with a summary, `[HasPermission]` or `[HasPermissionSkipValidate]` (only Auth and ApprovalLink may skip),
  every parameter `[Required]` with a `From*` source (`IFormFile` excepted), name prefix agrees with the verb, async without an `Async` suffix.
- Models: no entity types, input strings bounded, input enums `[EnumDataType]`, `[AutoTrim]` only on `IValidatableObject`, response setters internal.
- Services: `[ScopedLifetime]`, derive from `ServiceBase` (`TokenService` excepted), CQRS methods only (three internal helper services excepted).
- When a rule needs an exception, add it to the test with a comment saying why; do not loosen the rule.
