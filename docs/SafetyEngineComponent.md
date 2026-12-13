# Safety Engine Design

## Goal

The safety engine evaluates every operator message after provenance succeeds and before whitelist/routing/model use. It produces a per-message verdict and attaches that verdict as workflow metadata.

Engine works on policies, rules and pattern matching providing a versatile and powerful engine.

## Components

| Type | Responsibility |
| --- | --- |
| `SafetyExecutor` | Build evaluation context, invoke rules, attach verdict tags, route result |
| `SafetyRuleEngine` | Evaluate rules sequentially and aggregate the result |
| `ISafetyRule` | Rule extension contract |
| `SafetyRuleResult` | Rule action, severity, reason, score, and indicators |
| `SafetyEvaluationResult` | Aggregate allowed/blocked result |
| `SafetyReviewExecutor` | Review branch; placeholder in current graph |

## Rule set

When no custom `ISafetyRule` registrations are supplied, `SafetyExecutor` installs these rules:

- blocklist
- code injection
- data exfiltration
- encoding evasion
- harmful content
- maximum length
- PII detection
- prompt injection
- repetition attack
- role escalation
- system-prompt extraction
- token limit
- URL block

The list is a platform default, not a model provider filter.

## Evaluation model

Each rule returns one of Allow, Warn, or Block semantics represented by `SafetyAction`, a severity, and a score. `SafetyEvaluationResult.FromResults`:

- marks blocked when any result has Block action;
- computes the highest violation severity;
- sums result scores;
- merges matched safety indicators;
- summarizes warnings or the first blocking rule.

Rules are evaluated sequentially and rule exceptions are converted into blocks by default. In the active async path, a blocking result alone does not stop later rules: `StopOnFirstBlock` currently only logs a warning. Short-circuiting on a Block result is implemented only in the synchronous `Evaluate` method.

## Workflow decision

`SafetyExecutor` adds these metadata values to the original message:

- `SafetyScore`
- canonical safety verdict
- legacy lowercase safety score/result keys

The workflow routes on the canonical verdict:

```mermaid
flowchart LR
    P["Validated message"] --> S["SafetyExecutor"]
    S -->|explicitly allowed| W["Whitelist / normal processing"]
    S -->|blocked or absent verdict| R["SafetyReviewExecutor"]
```

Anything not explicitly allowed is treated as requiring review. This is fail-closed routing. The review branch terminates at the review notice; human approval and case escalation are not yet implemented.

## Configuration

Two settings types exist:

- `SafetyEngineSettings` in the shared Contracts settings object;
- `SafetyEngineOptions` used directly by `SafetyRuleEngine`.

The shared object exposes custom terms/patterns, blocked response text, rate/output controls, stop-on-block, and treat-errors-as-blocks. The active `SafetyExecutor` currently constructs the engine without mapping `SentinelCoreSettings.SafetyEngine` into `SafetyEngineOptions`, so the default options govern current execution. Custom rule classes can instead be supplied through DI.

## Review and blocked-message behavior

The graph does not terminate blocked messages immediately. It sends them to `SafetyReviewExecutor`, which emits a processing notice and forwards the original message after a placeholder delay. Human approval, case blocking and operator escalation are not implemented yet. A blocked message must not take down or stay in the workflow, they should be tagged case status update (if one) and sent for further processing depending on scenario.

This is a known implementation gap. Do not treat the review branch as human approval, case blocking, or a completed escalation process until those behaviors are implemented.

## Failure behavior

- Failures never take down workflow, workflow must be kept open for next signal
- Provenance and hash (Security Module) are evaluated before safety; quarantined input never reaches rules.
- Rule exceptions block by default.
- If the safety executor itself fails, the step halts and the operator sees a notice. The caller must not interpret a halt as an approved verdict.
- Missing/ambiguous verdicts use the review branch.

## Extending the engine

Add a rule by implementing `ISafetyRule` and registering it in DI. A rule must be deterministic for the supplied `SafetyEvaluationContext`, honor cancellation, and return a typed severity/action. If custom registrations are used, the engine intentionally uses that collection instead of the built-in collection; register the desired complete rule set.
