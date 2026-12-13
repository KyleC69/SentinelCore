## Parent

Spec: Core workflow safety guardrails (#25)

## What to build

Safety-related documentation is updated to describe the new `SentinelCore.Safety` project, the settings contract, the metadata keys, the verdict-to-status mapping, and the removal of the old middleware.

## Acceptance criteria

- [ ] `docs/SafetyEngineComponent.md` reflects the new project structure and public interfaces.
- [ ] `docs/OrchestrationComponent.md` reflects the reordered investigation branch and `CaseStatusRouterExecutor`.
- [ ] Settings documentation lists only the supported safety settings.
- [ ] A short migration note explains that `SafetyEngineAgent` middleware and the removed settings flags are no longer available.

## Blocked by

- 04 Rewrite SafetyExecutor to use the new engine and stamp metadata
- 05 Inline review-agent handoff for borderline warnings
- 06 Remove old SafetyEngineAgent middleware and demo safety code
