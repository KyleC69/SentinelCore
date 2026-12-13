## Parent

Spec: Core workflow safety guardrails (#25)

## What to build

End-to-end workflow tests verify the chat path (no case created, message allowed) and the investigation path (case created, safety block advances case to `Blocked`, operator sees blocked response) using test-specific safety engine compositions.

## Acceptance criteria

- [ ] Test composition uses a no-op `ISafetyRuleEngine` that always allows.
- [ ] Chat message reaches the direct-answer branch without creating a case.
- [ ] Test composition uses a blocking `ISafetyRuleEngine`.
- [ ] Investigation message creates a case, safety blocks, and case status advances to `Blocked`.
- [ ] Both tests run deterministically without external services.

## Blocked by

- 03 Reorder investigation path and add case-status routing
- 04 Rewrite SafetyExecutor to use the new engine and stamp metadata
- 05 Inline review-agent handoff for borderline warnings
- 06 Remove old SafetyEngineAgent middleware and demo safety code
