## Parent

Spec: Core workflow safety guardrails (#25)

## What to build

The core workflow's safety executor delegates evaluation to the new `ISafetyRuleEngine`, stamps the canonical safety metadata keys on the message, constructs the operator-facing blocked response from settings, and is wired into the graph without mutating case state.

## Acceptance criteria

- [ ] `SafetyExecutor` rewritten to consume `ISafetyRuleEngine` and `SafetyEngineOptions`.
- [ ] Executor stamps `SafetyResultKey` (`allowed`/`warned`/`blocked`/`reviewed`), `SafetyVerdictKey` (`True`/`False`), and `SafetyScoreKey`.
- [ ] Blocked messages yield a response using `BlockedResponseMessage` with a sensible fallback.
- [ ] `SafetyExecutor` does not call `ICaseFlowEngine` directly.
- [ ] Old demo `SafetyExecutor` implementation removed.
- [ ] `TheCoreWorkflow` graph uses the new executor.

## Blocked by

- 01 Scaffold SentinelCore.Safety project, trim stale settings, and wire options mapping
- 02 Move and harden default safety rules into SentinelCore.Safety
- 03 Reorder investigation path and add case-status routing
