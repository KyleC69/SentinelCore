## Destination

A buildable design spec (and tracer-bullet ticket set) for SentinelCore's core-workflow safety guardrails: inbound message safety evaluation, case-status routing on safety outcomes, and a review-agent handoff for flagged messages. The existing toy-like safety engine is replaced with a clean, settings-driven, testable implementation that the workflow actually consumes.

## Notes

- **Domain**: SentinelCore forensic-investigation platform. Safety vocabulary lives in `GLOSSARY.md` (`Safety Gate`, `Safety Rule`, `Safety Severity`, `Blocked`, `Escalated`, `Alerted`).
- **Authority**: `docs/SafetyEngineComponent.md` plus `CaseStatus.cs` lifecycle rules. The current implementation is a demo and will be rewritten rather than patched.
- **Skills to consult**: `/grilling` for unresolved product decisions; `/domain-modeling` when terminology or lifecycle states change; `/codebase-design` for module seams.
- **Standing preferences**: keep lifecycle ownership in `ICaseFlowEngine`; surface safety events through `ISystemReporter` for now; defer a first-class notification abstraction.

## Live tickets (frontier first)

*None.*

Blocked:

*None.*

## Decisions so far

- [Safety rule engine contract](https://github.com/KyleC69/SentinelCore/issues/20): new `SentinelCore.Safety` project; single async `EvaluateAsync`; `StopOnFirstBlock` honored; rule errors default to `Block`; DI-registered rules with built-in default fallback; immutable `SafetyEngineOptions` mapped from settings.
- [Safety settings-to-runtime mapping](https://github.com/KyleC69/SentinelCore/issues/21): old demo code removed; `SentinelCore.Safety` owns `AddSentinelCoreSafety`; settings trimmed to `BlockedResponseMessage`, `CustomBlocklistTerms`, `CustomBlocklistPatterns`, `StopOnFirstBlock`, `TreatRuleErrorsAsBlocks`; no kill switch.
- [Case-status routing for safety outcomes](https://github.com/KyleC69/SentinelCore/issues/22): case creation is reordered before the safety gate for non-chat paths; `SafetyExecutor` stamps metadata only; `CaseStatusRouterExecutor` reads metadata and calls `ICaseFlowEngine.AdvanceCaseAsync`; `blocked` → `Blocked`, high-score/critical warnings → `Escalated`, lower warnings → `AwaitingInput`, review-agent allow → no status change.
- [Review-agent executor contract](https://github.com/KyleC69/SentinelCore/issues/23): no separate executor needed; the existing `SafetyAgent` preset in `SentinelAgentFactory` is used when an agentic review is required.
- [Remove or repurpose SafetyEngineAgent middleware](https://github.com/KyleC69/SentinelCore/issues/24): the old `SafetyEngineAgent` middleware and demo safety engine code are removed as part of the `SentinelCore.Safety` rewrite.

## Not yet specified

- Exact rule-set composition after the rewrite (which rules stay, which are consolidated, whether blocklist remains the primary weighted rule).
- Threshold values for warning-to-escalation score bands.
- How the review agent is invoked from within the new `SafetyExecutor` (inline call vs. separate executor step).

## Out of scope

- A first-class notification/alert service abstraction (emit events via `ISystemReporter`; notifications are a future effort).
- Output-safety / response sanitization on the way back to the operator.
- Human-approval queue UI or persistent review queue.
