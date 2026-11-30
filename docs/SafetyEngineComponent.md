---
title: "Safety Engine Component"
status: Active
component: SafetyEngine
last_updated: 2026-11-29
version: v2.0
---

# SentinelCore Safety Engine Component

This document inventories the safety-rule engine and distinguishes the implemented executor path from separate integration surfaces.

**Project:** `SentinelCore.Orchestrations`

**Namespace:** `SentinelCore.Orchestrations.SafetyEngine`

**Active workflow caller:** `SentinelCore.Orchestrations.Workflows.Executors.SafetyExecutor`

**Related agent adapter:** `SafetyEngineAgent` (separate from the active executor path)

Use this document when changing safety-rule evaluation, workflow routing, or safety metadata propagation.

## Implementation Note

`SafetyExecutor` uses 13 default rules when no `ISafetyRule` services are supplied. It evaluates the message, stamps the fresh verdict onto the message through `ApplySafetyTags` (`IsAllowed` verdict metadata plus the safety score), and routes on the stamped metadata: an approval edge continues the pipeline and any message that is not explicitly approved — including one that never received a verdict — is held by `SafetyReviewExecutor`, which escalates through `EscalatedExecutor`. The gate therefore fails closed against unverdict messages rather than dead-ending the run.

## Purpose

The Safety Engine evaluates a prompt against configured safety rules before the prompt is allowed to continue through the orchestration workflow. It is a rule-based, fail-safe subsystem that returns structured results and can block unsafe content.

The current implementation has two layers:

1. `SafetyEngineAgent`, which evaluates prompts as middleware in the agent pipeline.
2. `SafetyExecutor`, which is a workflow executor that calls the safety engine and reacts to the resulting safety verdict.

## Current Architectural Role

The executor does not implement the engine itself. It invokes the engine and forwards the result into the workflow graph.

This is the intended split today:

- `SafetyExecutor` is the workflow step.
- `SafetyRuleEngine` evaluates the configured rules.
- `SafetyEngineAgent` is the middleware adapter used by the agent pipeline.
- `BlocklistRule` and the other rules provide the rule-level verdicts.

## Current Runtime Flow

```mermaid
flowchart LR
    A[Workflow input ChatMessage] --> B[SafetyExecutor]
    B --> C[SafetyRuleEngine]
    C --> D[ISafetyRule implementations]
    D --> E[SafetyEvaluationResult]
    E --> F{DetectionBoolResult.IsTrue?}
    F -- No --> G[PatternCheckExecutor]
    F -- Yes --> H[SafetyReviewExecutor]

    I[Separate agent path] --> J[SafetyEngineAgent]
    J --> C
```

## Contracts

### `ISafetyRule`

Rules are implemented in [SafetyEngine/ISafetyRule.cs](../projects/SentinelCore.Orchestrations/SafetyEngine/ISafetyRule.cs).

```csharp
Task<SafetyRuleResult> EvaluateAsync(SafetyEvaluationContext context, CancellationToken cancellationToken = default);
```

Rules are stateless. They inspect `SafetyEvaluationContext` and return a `SafetyRuleResult`.

### `SafetyEvaluationContext`

The evaluation context provides the input messages and convenience accessors such as `CombinedText`.

### `SafetyRuleResult`

Each rule returns one of the shared outcomes:

- `Allow`
- `Warn`
- `Block`

The result carries the rule name, severity, and reason.

### `SafetyEvaluationResult`

The engine aggregates rule results into a single evaluation object with:

- `IsAllowed`
- `HighestSeverity`
- `Summary`
- `TotalScore`

## Engine Behavior Today

### `SafetyRuleEngine`

`SafetyRuleEngine` is the canonical engine implementation. It evaluates all registered rules in order and returns a `SafetyEvaluationResult`.

Current behavior:

- Executes each rule sequentially.
- Short-circuits when configured to stop on first block.
- Treats rule failures as blocks by default.
- Emits logging through its internal logger factory.

### `SafetyEngineAgent`

`SafetyEngineAgent` is the middleware-facing adapter that:

- evaluates the same rule set,
- attaches the `SafetyEvaluationResult` into `AgentRunOptions.AdditionalProperties`,
- returns a blocked response when the evaluation fails,
- forwards allowed prompts to the inner agent.

## Workflow Executor Behavior

### `SafetyExecutor`

`SafetyExecutor` is a workflow executor that calls the engine and does not own the safety policy itself.

Current behavior:

- Validates null input and reports through `ISystemReporter`.
- Builds a `SafetyEvaluationContext` from the incoming `ChatMessage`.
- Calls `SafetyRuleEngine.EvaluateAsync(...)` with the DI-supplied rules or the built-in defaults.
- Stamps the verdict onto the message through `ApplySafetyTags`: the `IsAllowed` verdict key plus `SafetyScore`/`safetyScore`/`safetyResult` metadata.
- Returns a `DetectionBoolResult`-shaped decision for route selection, where `IsTrue` means the message was detected/blocked; the workflow's conditional edges read the stamped metadata (`SafetyApproved`) so the verdict is the source of truth.
- Publishes the validated message to `WorkFlowStateKeys.PROMPT` shared state.

It is intentionally a caller of the safety engine, not the engine implementation.

## Rule Source

`SafetyExecutor` defaults to 13 rules when no `ISafetyRule` services are supplied — null or empty DI registrations fall back to the built-in collection, because a safety gate with zero rules would silently allow everything. `BlocklistRule` is one of those rules and consumes `SafetyTriggerTerms.GetAllIndicators()`; the remaining defaults cover code injection, data exfiltration, encoding evasion, harmful content, limits, PII, prompt injection, repetition, role escalation, system-prompt extraction, tokens, and URL blocking.

## Template Alignment

Workflow executors should follow the conventions in [ExecutorTemplate.cs](../projects/SentinelCore.Orchestrations/Workflows/Executors/ExecutorTemplate.cs):

- class extends `Executor`
- `[YieldsOutput(typeof(...))]`
- `[MessageHandler]` on the handler method
- conventional constructor
- `ISystemReporter` for executor output
- `ProcessMessageAsync` for domain logic

`SafetyExecutor` now follows that pattern for its logging/output flow and delegates safety evaluation to the engine.

## Known Gaps

- `safety settings and output-sanitization options are not consistently applied across the executor path` — `SafetyEngineSettings` documents switches such as `EnableOutputSanitization` and rate limiting that the executor does not consult for all paths.
- The review executor routes to `EscalatedExecutor`; it is not evidence of a complete human-style or remediation review pipeline.
- The middleware-oriented `SafetyEngineAgent` remains a separate surface from the executor gate.

## Documentation Scope

This document is the canonical reference for the current safety-engine implementation. It is aligned to what exists in the repository today, not to future proposed behavior.

## Change Table

| Version | Date | Author | Change summary |
| --- | --- | --- | --- |
| 2.0.0 | unknown | unknown | Corrected the active rule count, executor result shape, blocked-route destination, and disabled message-tagging status. |
| 2.1.0 | unknown | Kyle Crowder | Aligned with source: `ApplySafetyTags` is active and stamps the `IsAllowed` verdict plus safety scores; routing reads the stamped metadata with approval/review edges (`SafetyApproved`/`SafetyReviewRequired`) that fail closed against unverdict messages; removed the stale blocked-route caveat, corrected `SafetyEvaluationResult` members, and documented the zero-rule DI fallback plus remaining gaps. |
