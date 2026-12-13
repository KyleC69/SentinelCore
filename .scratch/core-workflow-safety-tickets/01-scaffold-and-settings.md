## Parent

Spec: Core workflow safety guardrails (#25)

## What to build

A new `SentinelCore.Safety` project that the host can register and resolve, plus a cleaned-up `SafetyEngineSettings` contract that only exposes settings the new inbound safety gate actually uses. The project should depend only on `SentinelCore.Contracts`, expose a single async `ISafetyRuleEngine` entry point, and map settings to immutable runtime options at registration time.

## Acceptance criteria

- [ ] `SentinelCore.Safety` project created and referenced by `SentinelCore.Orchestrations`; it depends only on `SentinelCore.Contracts`.
- [ ] `ISafetyRuleEngine` interface exposes a single async `EvaluateAsync(SafetyEvaluationContext, CancellationToken)` returning `SafetyEvaluationResult`.
- [ ] Immutable `SafetyEngineOptions` record exists with `BlockedResponseMessage`, `StopOnFirstBlock`, `TreatRuleErrorsAsBlocks`, and `WarningEscalationScoreThreshold`.
- [ ] `SafetyEngineSettings` has `IsEnabled`, `EnableOutputSanitization`, `EnableRateLimiting`, and `MaxRequestsPerMinute` removed and `WarningEscalationScoreThreshold` added.
- [ ] `AddSentinelCoreSafety` extension registers the engine and maps `SafetyEngineSettings` to `SafetyEngineOptions`.
- [ ] Build succeeds; smoke test resolves a non-null `ISafetyRuleEngine` from a test service provider.

## Blocked by

None (can start immediately)
