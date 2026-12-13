## Resolution

The old safety engine code is a demo and will be fully removed rather than migrated or patched. A clean `SentinelCore.Safety` project will be introduced as a replacement.

### What is removed

All existing safety-engine implementation files under `SentinelCore.Orchestrations` are deleted, including:

- `SafetyEngine/` directory and all rule files.
- `Workflows/Executors/SafetyExecutor.cs`.
- Related DI registrations and executor-factory references.

### What replaces it

A new project, `SentinelCore.Safety`, will host:

- `ISafetyRuleEngine` with a single async `EvaluateAsync` entry point.
- Immutable `SafetyEngineOptions` runtime configuration.
- DI-registered `ISafetyRule` rules with a built-in default fallback.
- Extension method `IServiceCollection.AddSentinelCoreSafety(SentinelCoreSettings)` that:
  - Maps `SafetyEngineSettings` to `SafetyEngineOptions`.
  - Registers the default rule set plus any custom terms/patterns from settings.
  - Does **not** provide a kill switch; the safety gate is always active.

### Settings surface

`SafetyEngineSettings` is trimmed to the fields the new engine actually uses:

- `BlockedResponseMessage` — consumed by the workflow executor to build the operator-facing block response.
- `CustomBlocklistTerms` — added to the default weighted `BlocklistRule` indicators.
- `CustomBlocklistPatterns` — registered as a separate regex-based blocklist rule.
- `StopOnFirstBlock` — passed through to `SafetyEngineOptions`.
- `TreatRuleErrorsAsBlocks` — passed through to `SafetyEngineOptions`.

The following fields are removed because they are not part of the inbound safety gate:

- `IsEnabled`
- `EnableOutputSanitization`
- `EnableRateLimiting`
- `MaxRequestsPerMinute`

### Registration

`AddSentinelCore` in `SentinelCore.Orchestrations` will call `services.AddSentinelCoreSafety(settings)` after the new project exists. The workflow executor that consumes `ISafetyRuleEngine` will be reintroduced in a later implementation ticket.
