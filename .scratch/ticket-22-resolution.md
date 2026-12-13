## Resolution

The core workflow is reordered so that a case exists before the safety gate runs for non-chat paths. The safety gate then operates on a case-backed message, and a downstream executor maps the safety outcome to the correct `CaseStatus` via `ICaseFlowEngine.AdvanceCaseAsync`.

### Workflow order

For investigation-bound messages:

1. Case creation happens first.
2. Pre-case safety screen runs on the message (with `CASE_ID` available).
3. Signal classification / investigation proceeds.
4. A `CaseStatusRouterExecutor` reads the safety metadata and advances the case to the appropriate status.

For chat / direct-answer messages:

- No case is created.
- Safety still runs as a gate, but there is no `CASE_ID` and therefore no case-status routing.

### Safety metadata contract

The safety executor stamps the message with:

- `SafetyResultKey` (`"SafetyResult"`) — the canonical verdict: `allowed`, `warned`, `blocked`, or `reviewed`.
- `SafetyVerdictKey` (`"IsAllowed"`) — `bool.TrueString` / `bool.FalseString` for fast routing.
- `SafetyScoreKey` (`"SafetyScore"`) — aggregate score from the engine.

The status router reads these keys from `ChatMessage.AdditionalProperties` and reads the case id from shared state under `WorkFlowStateKeys.CASE_ID`.

### Verdict-to-status mapping

| Safety outcome | Aggregate score | Case status |
| --- | --- | --- |
| `blocked` | any | `Blocked` |
| `warned`, severity High/Critical or score above configured escalation threshold | above threshold | `Escalated` |
| `warned`, severity Medium/Low and score below escalation threshold | below threshold | `AwaitingInput` |
| `allowed` after review | any | no status change |
| `allowed` (no review) | any | no status change |

The escalation score threshold is part of `SafetyEngineOptions` so it can be configured at registration time.

### Review agent outcome

The review agent runs inline as part of the safety gate when the initial result is `warned` and the score or severity indicates review is needed. Its output is a final verdict (`allowed` or `blocked`). If the review agent allows the message, the case proceeds without a status change; the review is logged via `ISystemReporter`.

### Component ownership

- `SafetyExecutor` owns safety evaluation and metadata stamping only.
- `CaseStatusRouterExecutor` owns reading safety metadata, reading `CASE_ID`, and calling `ICaseFlowEngine.AdvanceCaseAsync`.
- `ICaseFlowEngine` remains the sole owner of case-status transitions.

### Next

- Ticket #23 resolves the review-agent executor contract.
- Ticket #24 resolves the fate of the existing `SafetyEngineAgent` middleware.
