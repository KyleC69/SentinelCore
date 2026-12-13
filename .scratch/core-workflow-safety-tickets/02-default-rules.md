## Parent

Spec: Core workflow safety guardrails (#25)

## What to build

The existing built-in safety rules run inside the new engine with correct sequential evaluation, short-circuiting, exception handling, and support for organization-specific custom terms and regex patterns from settings.

## Acceptance criteria

- [ ] Default rules (blocklist, injection, exfiltration, encoding evasion, harmful content, max length, PII, prompt injection, repetition, role escalation, system prompt extraction, token limit, URL block) live in `SentinelCore.Safety`.
- [ ] Custom blocklist terms from settings augment the default weighted blocklist indicators rather than replacing them.
- [ ] Custom blocklist patterns from settings register as a dedicated regex-based rule.
- [ ] `StopOnFirstBlock` stops evaluation on the first `Block` result.
- [ ] `TreatRuleErrorsAsBlocks` converts rule exceptions to `Block` results when enabled; otherwise records a warning.
- [ ] Cancellation token is honored; the engine does not start its own timeouts.
- [ ] Unit tests verify each behavior through injected fake `ISafetyRule` implementations.

## Blocked by

- 01 Scaffold SentinelCore.Safety project, trim stale settings, and wire options mapping
