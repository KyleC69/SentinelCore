## Parent

Spec: Core workflow safety guardrails (#25)

## What to build

The old `SafetyEngineAgent` middleware, its builder extensions, and the demo safety engine code are removed from `SentinelCore.Orchestrations`, leaving one source of truth for safety behavior.

## Acceptance criteria

- [ ] `SentinelCore.Orchestrations/SafetyEngine` directory and the old `SafetyExecutor` removed.
- [ ] `SafetyEngineAgent` and `SafetyEngineAgentBuilderExtensions` removed.
- [ ] No remaining registration or call site references the old middleware or demo engine.
- [ ] Build succeeds; tests that covered only deleted code are removed or retargeted to the new engine.

## Blocked by

- 02 Move and harden default safety rules into SentinelCore.Safety
- 04 Rewrite SafetyExecutor to use the new engine and stamp metadata
- 05 Inline review-agent handoff for borderline warnings
