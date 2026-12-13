## Resolution

The rewritten safety rule engine will have the following contract and shape.

### Project location

Create a new project `SentinelCore.Safety` that depends only on `SentinelCore.Contracts`. `SentinelCore.Orchestrations` will reference `SentinelCore.Safety` and host the workflow executors that consume it. This gives the engine a clean seam and lets it be tested in isolation without taking a dependency on the orchestration layer.

### Public interface

A single async entry point:

```csharp
public interface ISafetyRuleEngine
{
    Task<SafetyEvaluationResult> EvaluateAsync(
        SafetyEvaluationContext context,
        CancellationToken cancellationToken = default);
}
```

No synchronous overload. Callers that historically used the sync path will pass a token and `await`. The engine does not own timeout policy; the caller provides whatever cancellation/timeout semantics the workflow requires.

### Short-circuit semantics

`StopOnFirstBlock` stops rule evaluation as soon as any rule returns `SafetyAction.Block`. The option is part of the immutable runtime options passed to the engine. This applies to the async path; there is no separate sync behavior.

### Rule error handling

Rule exceptions are converted into a `Block` result by default. The behavior is configurable through the runtime options (`TreatRuleErrorsAsBlocks`), but the default remains fail-closed.

### Default rule set

Rules are supplied to the engine through DI registration. The host registers `IEnumerable<ISafetyRule>`; the library provides an extension such as `AddDefaultSafetyRules()` that registers the built-in set. If no custom rules are registered, the engine falls back to the default set. This keeps the engine itself free of rule-type knowledge while preserving out-of-the-box behavior.

### Runtime options

The engine consumes an immutable `SafetyEngineOptions` record at runtime. `SentinelCoreSettings.SafetyEngine` remains the mutable, host-facing DTO. Mapping from settings to options happens at DI registration time (detailed in ticket #21).

### Result model

Keep the existing `SafetyRuleResult` / `SafetyEvaluationResult` shape: action, severity, reason, score, and matched indicators. No per-rule timing or status enum is added at this stage.

### Reporting

The engine accepts `ISystemReporter` (already in `SentinelCore.Contracts`) for workflow-level warnings and informationals. It does not reference orchestrations or UI.

### Next

- Ticket #21 resolves the settings-to-options mapping and DI registration surface.
- Ticket #22 (case-status routing) and #24 (SafetyEngineAgent disposition) are now unblocked by this decision and can be picked up after #21.
