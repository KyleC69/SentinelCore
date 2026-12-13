## Parent

Spec: Core workflow safety guardrails (#25)

## What to build

For investigation messages, the workflow creates a case before running safety evaluation. A new executor reads the safety metadata and advances the case to the correct `CaseStatus` via `ICaseFlowEngine`. Chat messages are safety-checked without creating a case and do not touch case state.

## Acceptance criteria

- [ ] Investigation branch creates the case before the safety gate runs.
- [ ] `CASE_ID` is available in shared workflow state when safety runs on the investigation path.
- [ ] New `CaseStatusRouterExecutor` reads `SafetyResultKey`, `SafetyVerdictKey`, `SafetyScoreKey`, and `CASE_ID`.
- [ ] Verdict `blocked` advances the case to `Blocked`.
- [ ] Verdict `warned` with high/critical severity or score above `WarningEscalationScoreThreshold` advances to `Escalated`; otherwise to `AwaitingInput`.
- [ ] Verdict `allowed` or `reviewed` makes no status change.
- [ ] Absent `CASE_ID` is a no-op (chat path).
- [ ] Unit tests cover each mapping and the no-case path.

## Blocked by

- 01 Scaffold SentinelCore.Safety project, trim stale settings, and wire options mapping
