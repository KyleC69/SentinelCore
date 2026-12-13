## Parent

Spec: Core workflow safety guardrails (#25)

## What to build

When the safety engine produces a warning above the escalation threshold, the existing `SafetyAgent` preset is invoked through `ISentinelAgentFactory` to render a final verdict. If it allows, the message proceeds with `reviewed` metadata and no case status change.

## Acceptance criteria

- [ ] `SafetyExecutor` invokes `ISentinelAgentFactory.CreateAgentAsync(AgentPreset.SafetyAgent, ...)` when the warning meets the review threshold.
- [ ] Review agent response is interpreted as `allowed` or `blocked`.
- [ ] If review allows, `SafetyResultKey` is set to `reviewed`, `SafetyVerdictKey` to `True`, and no status transition occurs.
- [ ] If review blocks, `SafetyResultKey` is `blocked`, `SafetyVerdictKey` is `False`, and the case advances to `Blocked`.
- [ ] Review activity is reported through `ISystemReporter`.
- [ ] A test verifies the review handoff using a fake `ISentinelAgentFactory`.

## Blocked by

- 01 Scaffold SentinelCore.Safety project, trim stale settings, and wire options mapping
- 04 Rewrite SafetyExecutor to use the new engine and stamp metadata
