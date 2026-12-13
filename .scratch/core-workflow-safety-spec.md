# Spec: Core Workflow Safety Guardrails

## Problem Statement

The SentinelCore safety gate today is a demo-quality implementation: the `SafetyRuleEngine` has divergent sync and async paths, `StopOnFirstBlock` is broken in the async path, settings from `SentinelCoreSettings.SafetyEngine` are ignored, and the review branch is a placeholder that forwards blocked messages after a delay. The core workflow does not route safety outcomes to case statuses (`Blocked`, `Escalated`, `AwaitingInput`), and a separate `SafetyEngineAgent` middleware duplicates concepts. We need a single, settings-driven, testable safety system that the core workflow actually consumes, with correct routing and a clean review handoff.

## Solution

Replace the existing safety engine with a new `SentinelCore.Safety` project that provides a single async rule engine. Register it through DI, map settings to immutable runtime options, and wire it into the core workflow. Reorder the investigation path so a case exists before the safety gate runs. Stamp safety metadata on messages, then let a dedicated downstream executor advance the case to the correct `CaseStatus`. For borderline cases, invoke the existing `SafetyAgent` preset through `ISentinelAgentFactory` as an inline review step. Remove the old demo code and the `SafetyEngineAgent` middleware entirely.

## User Stories

1. As an operator, I want every inbound message evaluated against safety rules, so that harmful or policy-violating signals do not reach the model.
2. As an operator, I want the safety gate to be fail-closed, so that rule errors and ambiguous verdicts default to a block/review path instead of silently allowing the message.
3. As an operator, I want safety evaluation to honor cancellation and not own its own timeouts, so that the workflow's budget and cancellation policy are respected.
4. As an operator, I want the safety gate to short-circuit on a block when configured, so that evaluation stops as soon as a terminal rule fires.
5. As an operator, I want blocked investigation cases to move to `Blocked`, so that the case lifecycle reflects that only human intervention can continue them.
6. As an operator, I want high-risk warnings to move a case to `Escalated`, so that a human reviews borderline but serious signals.
7. As an operator, I want lower-risk warnings to move a case to `AwaitingInput`, so that the platform pauses for clarification before continuing.
8. As an operator, I want chat/direct-answer messages to be safety-checked without creating a case, so that casual questions are not unnecessarily recorded as investigations.
9. As a host developer, I want to add custom blocklist terms and regex patterns through settings, so that organization-specific policy can be enforced without forking the engine.
10. As a host developer, I want custom terms to augment the default weighted blocklist rather than replace it, so that base protections remain intact.
11. As a host developer, I want the safety engine to be always on, so that there is no accidental kill switch that disables the gate.
12. As a host developer, I want safety rules supplied through DI, so that I can replace, extend, or unit-test the rule set independently.
13. As a host developer, I want a dedicated project for safety concerns, so that the dependency graph is clean and the engine can be tested in isolation.
14. As a maintainer, I want the safety executor to only stamp metadata and not mutate case state, so that lifecycle ownership stays in `ICaseFlowEngine`.
15. As a maintainer, I want a separate status-routing executor to read the safety metadata and advance the case, so that the safety gate does not need to know about case ids.
16. As a maintainer, I want the existing `SafetyAgent` preset reused for inline review, so that agent construction goes through `ISentinelAgentFactory` and no new agent definition is needed.
17. As a maintainer, I want the old `SafetyEngineAgent` middleware and demo safety code removed, so that there is one source of truth for safety behavior.
18. As a tester, I want to test the engine through its public interface with injected rules, so that tests are fast and deterministic.
19. As a tester, I want status routing tested through the `ICaseFlowEngine` seam, so that the test does not depend on a real database.
20. As a tester, I want the workflow integration tested with a no-op safety engine for the chat path and a blocking engine for the investigation path, so that routing behavior is verified end-to-end.

## Implementation Decisions

### Module structure

- Create a new project `SentinelCore.Safety` that depends only on `SentinelCore.Contracts`.
- `SentinelCore.Orchestrations` will reference `SentinelCore.Safety` and host the workflow executors that consume it.
- Remove the existing `SentinelCore.Orchestrations/SafetyEngine` directory, `Workflows/Executors/SafetyExecutor.cs`, and `SafetyEngineAgent` middleware code. Remove the executor registration and factory references.

### Public safety engine interface

- The engine exposes a single async entry point:
  - `Task<SafetyEvaluationResult> EvaluateAsync(SafetyEvaluationContext context, CancellationToken cancellationToken)`
- No synchronous overload. Callers provide cancellation/timeout semantics via the token.
- The engine accepts `ISystemReporter` for workflow-level reporting but does not reference orchestrations.

### Runtime options

- Introduce an immutable `SafetyEngineOptions` record in `SentinelCore.Safety`.
- Map from `SentinelCoreSettings.SafetyEngine` at registration time.
- Options include:
  - `BlockedResponseMessage`
  - `StopOnFirstBlock`
  - `TreatRuleErrorsAsBlocks`
  - `WarningEscalationScoreThreshold` (for mapping warnings to `Escalated` vs. `AwaitingInput`)
- `IsEnabled`, `EnableOutputSanitization`, `EnableRateLimiting`, and `MaxRequestsPerMinute` are removed from `SafetyEngineSettings` because they are not part of the inbound safety gate.

### Rule registration

- Rules are supplied to the engine as `IEnumerable<ISafetyRule>` via DI.
- The library provides a default rule set registration helper.
- If no custom rules are registered, the engine falls back to the built-in default set.
- Custom blocklist terms are added to the default weighted `BlocklistRule` indicators.
- Custom blocklist patterns are registered as a separate regex-based rule.

### Rule evaluation behavior

- Rules are evaluated sequentially.
- `StopOnFirstBlock` stops evaluation on the first `Block` action.
- Rule exceptions are converted to `Block` results by default; configurable via `TreatRuleErrorsAsBlocks`.
- Result model preserves `SafetyRuleResult` and `SafetyEvaluationResult` shape: action, severity, reason, score, matched indicators.

### Workflow integration

- `AddSentinelCore` calls `services.AddSentinelCoreSafety(settings)` to register the engine and default rules.
- A new `SafetyExecutor` in `SentinelCore.Orchestrations` takes `ISafetyRuleEngine` and `ISystemReporter` and stamps safety metadata on the message.
- A new `CaseStatusRouterExecutor` takes `ICaseFlowEngine` and `ISystemReporter`, reads the safety metadata from the message, reads the case id from shared state, and calls `AdvanceCaseAsync` when the case id is present.

### Workflow graph changes

- For investigation-bound messages, case creation runs before the safety gate.
- The graph edge order becomes: provenance gate → security gate → chat-type router → (investigation branch) case creation → safety executor → status router → classifier/investigation team.
- For chat/direct-answer messages, no case is created and the status router is a no-op because `CASE_ID` is absent.

### Safety metadata contract

- The safety executor stamps these keys on `ChatMessage.AdditionalProperties`:
  - `SafetyResultKey` (`"SafetyResult"`) — canonical verdict string: `allowed`, `warned`, `blocked`, `reviewed`.
  - `SafetyVerdictKey` (`"IsAllowed"`) — `bool.TrueString` / `bool.FalseString`.
  - `SafetyScoreKey` (`"SafetyScore"`) — aggregate score.
- The status router reads these keys and the case id from shared state under `WorkFlowStateKeys.CASE_ID`.

### Verdict-to-status mapping

| Safety verdict | Score / severity | Case status |
| --- | --- | --- |
| `blocked` | any | `Blocked` |
| `warned` | High/Critical severity or score above `WarningEscalationScoreThreshold` | `Escalated` |
| `warned` | Medium/Low severity and score below threshold | `AwaitingInput` |
| `allowed` after review | any | no status change |
| `allowed` (no review) | any | no status change |

### Review-agent handoff

- The review agent is invoked inline by `SafetyExecutor` when the initial evaluation produces a warning that meets the review threshold.
- The existing `SafetyAgent` preset is created through `ISentinelAgentFactory.CreateAgentAsync(AgentPreset.SafetyAgent, ...)`.
- The review agent returns a final verdict (`allowed` or `blocked`). If it allows, the message proceeds with `SafetyResultKey` set to `reviewed` and no case status change.
- Review activity is reported through `ISystemReporter`.

### Blocked response

- The operator-facing block message is constructed by `SafetyExecutor` using `BlockedResponseMessage` from options, with a fallback default.
- The engine itself returns only the verdict and diagnostic data; it does not format user-facing text.

## Testing Decisions

- Tests target external behavior through the engine's public interface, not private implementation details.
- `SentinelCore.Safety` tests use injected `ISafetyRule` fakes to verify:
  - Sequential evaluation
  - `StopOnFirstBlock` short-circuit
  - Rule exception handling
  - Aggregate result computation
  - Default rule registration
- `SentinelCore.Orchestrations` tests verify:
  - `SafetyExecutor` stamps the expected metadata keys.
  - `CaseStatusRouterExecutor` calls `ICaseFlowEngine.AdvanceCaseAsync` with the expected status for each verdict/score combination.
  - `CaseStatusRouterExecutor` is a no-op when `CASE_ID` is absent.
- Integration tests use a test-specific workflow composition with a no-op safety engine for the chat path and a blocking engine for the investigation path, asserting correct routing and status changes.
- Prior art: existing tests for `SafetyRuleEngine` and `BlocklistRule` in `SentinelCore.Tests`; follow the same MSTest conventions and avoid mocking internal types.

## Out of Scope

- A first-class notification/alert service abstraction. Safety events surface through `ISystemReporter`; a future effort can subscribe and notify.
- Output safety / response sanitization on the way back to the operator.
- A persistent human-approval queue or review UI.
- Rate limiting as part of the safety engine.
- Changing the `CaseStatus` enum values or lifecycle transitions.

## Further Notes

- The new `SentinelCore.Safety` project should remain dependency-clean: only `SentinelCore.Contracts`.
- The existing `SafetyAgent` preset instructions may need refinement so the agent returns a deterministic verdict shape; that refinement is part of the implementation task, not this spec.
- Score thresholds for escalation should be chosen with representative adversarial and benign inputs in mind; the implementation should make the threshold configurable via settings so it can be tuned without code changes.
